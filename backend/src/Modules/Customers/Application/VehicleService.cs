using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Contracts;
using Najm.Modules.Customers.Domain;
using Npgsql;

namespace Najm.Modules.Customers.Application;

public sealed record VehicleInput(Guid VehicleCategoryId, Guid MakeId, Guid ModelId, Guid ColorId, int Year, string? PlateNumber);

/// <summary>A vehicle plus bilingual names of its category, make, model and color.</summary>
public sealed record VehicleView(CustomerVehicle Vehicle, IReadOnlyDictionary<Guid, LocalizedText> Names);

/// <summary>
/// A customer's vehicles. Exactly one active vehicle is the default once any exist.
/// (Blocking edits while a vehicle has an active booking is added with the Bookings module.)
/// </summary>
public sealed class VehicleService(NajmDbContext db, IVehicleCatalog catalog, TimeProvider clock)
{
    public async Task<List<VehicleView>> ListAsync(Guid customerId, CancellationToken ct)
    {
        var vehicles = await Active(customerId).AsNoTracking()
            .OrderByDescending(v => v.IsDefault).ThenBy(v => v.CreatedAt)
            .ToListAsync(ct);
        var names = await NamesAsync(vehicles, ct);
        return vehicles.Select(v => new VehicleView(v, names)).ToList();
    }

    public async Task<Result<VehicleView>> GetAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        var vehicle = await Active(customerId).AsNoTracking().SingleOrDefaultAsync(v => v.Id == id, ct);
        return vehicle is null ? CustomerAssetErrors.VehicleNotFound : await ViewAsync(vehicle, ct);
    }

    public async Task<Result<VehicleView>> CreateAsync(Guid customerId, VehicleInput input, bool makeDefault, CancellationToken ct)
    {
        var validated = await ValidateAsync(customerId, null, input, ct);
        if (!validated.IsSuccess)
        {
            return validated.Error;
        }

        var count = await Active(customerId).CountAsync(ct);
        if (count >= CustomerAssetErrors.MaxVehicles)
        {
            return CustomerAssetErrors.VehicleLimit;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var (spec, plate) = validated.Value;
        var vehicle = CustomerVehicle.Create(customerId, spec, input.Year, plate, clock.GetUtcNow());
        if (count == 0 || makeDefault)
        {
            await ClearDefaultAsync(customerId, vehicle.Id, ct);
            vehicle.SetDefault(true);
        }

        db.Add(vehicle);
        if (!await TrySaveAsync(ct))
        {
            return CustomerAssetErrors.PlateDuplicate;
        }

        await transaction.CommitAsync(ct);
        return await ViewAsync(vehicle, ct);
    }

    public async Task<Result<VehicleView>> UpdateAsync(Guid customerId, Guid id, VehicleInput input, CancellationToken ct)
    {
        var vehicle = await Active(customerId).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (vehicle is null)
        {
            return CustomerAssetErrors.VehicleNotFound;
        }

        var validated = await ValidateAsync(customerId, vehicle, input, ct);
        if (!validated.IsSuccess)
        {
            return validated.Error;
        }

        var (spec, plate) = validated.Value;
        vehicle.Update(spec, input.Year, plate, clock.GetUtcNow());
        if (!await TrySaveAsync(ct))
        {
            return CustomerAssetErrors.PlateDuplicate;
        }

        return await ViewAsync(vehicle, ct);
    }

    public async Task<Result<VehicleView>> SetDefaultAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var vehicle = await Active(customerId).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (vehicle is null)
        {
            return CustomerAssetErrors.VehicleNotFound;
        }

        await ClearDefaultAsync(customerId, vehicle.Id, ct);
        vehicle.SetDefault(true);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await ViewAsync(vehicle, ct);
    }

    /// <summary>Soft-deletes the vehicle. If it was the default, the oldest remaining vehicle becomes default.</summary>
    public async Task<Result> RemoveAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var vehicle = await Active(customerId).SingleOrDefaultAsync(v => v.Id == id, ct);
        if (vehicle is null)
        {
            return CustomerAssetErrors.VehicleNotFound;
        }

        var wasDefault = vehicle.IsDefault;
        vehicle.Remove(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        if (wasDefault)
        {
            var next = await Active(customerId).OrderBy(v => v.CreatedAt).FirstOrDefaultAsync(ct);
            next?.SetDefault(true);
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private async Task<Result<(VehicleSpec Spec, string Plate)>> ValidateAsync(
        Guid customerId, CustomerVehicle? existing, VehicleInput input, CancellationToken ct)
    {
        if (!PlateNumber.TryNormalize(input.PlateNumber, out var plate))
        {
            return CustomerAssetErrors.PlateInvalid;
        }

        var maxYear = clock.GetUtcNow().Year + 1;
        if (input.Year < CustomerAssetErrors.MinVehicleYear || input.Year > maxYear)
        {
            return CustomerAssetErrors.YearInvalid;
        }

        var spec = new VehicleSpec(input.VehicleCategoryId, input.MakeId, input.ModelId, input.ColorId);
        if (await catalog.ValidateAsync(spec, existing?.Spec, ct) is { } catalogError)
        {
            return catalogError;
        }

        var duplicate = await Active(customerId).AnyAsync(v => v.PlateNumber == plate && v.Id != (existing == null ? Guid.Empty : existing.Id), ct);
        if (duplicate)
        {
            return CustomerAssetErrors.PlateDuplicate;
        }

        return (spec, plate);
    }

    /// <summary>Saves, returning false if a concurrent request created the same plate (unique index).</summary>
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ix_customer_vehicles_customer_id_plate_number" })
        {
            return false;
        }
    }

    private IQueryable<CustomerVehicle> Active(Guid customerId) =>
        db.Set<CustomerVehicle>().Where(v => v.CustomerId == customerId && v.RemovedAt == null);

    private Task<int> ClearDefaultAsync(Guid customerId, Guid keepId, CancellationToken ct) =>
        Active(customerId).Where(v => v.IsDefault && v.Id != keepId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsDefault, false), ct);

    private async Task<VehicleView> ViewAsync(CustomerVehicle vehicle, CancellationToken ct) =>
        new(vehicle, await NamesAsync([vehicle], ct));

    private Task<IReadOnlyDictionary<Guid, LocalizedText>> NamesAsync(IReadOnlyCollection<CustomerVehicle> vehicles, CancellationToken ct) =>
        catalog.GetNamesAsync(
            vehicles.SelectMany(v => new[] { v.VehicleCategoryId, v.MakeId, v.ModelId, v.ColorId }).Distinct().ToList(),
            ct);
}
