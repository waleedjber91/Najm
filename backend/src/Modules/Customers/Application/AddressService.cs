using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Customers.Domain;

namespace Najm.Modules.Customers.Application;

public sealed record AddressInput(
    string? Label,
    double Latitude,
    double Longitude,
    string? Street,
    string? BuildingNumber,
    string? Floor,
    string? Apartment,
    string? Landmark,
    string? AccessInstructions,
    string? GateCode,
    string? ParkingDetails);

/// <summary>
/// A customer's saved addresses. Exactly one active address is the default once any exist.
/// Coverage is checked separately (GET /coverage/check) so customers can save addresses outside current areas.
/// </summary>
public sealed class AddressService(NajmDbContext db, TimeProvider clock)
{
    public Task<List<CustomerAddress>> ListAsync(Guid customerId, CancellationToken ct) =>
        Active(customerId).AsNoTracking()
            .OrderByDescending(a => a.IsDefault).ThenBy(a => a.CreatedAt)
            .ToListAsync(ct);

    public async Task<Result<CustomerAddress>> GetAsync(Guid customerId, Guid id, CancellationToken ct) =>
        await Active(customerId).AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct) is { } address
            ? address
            : CustomerAssetErrors.AddressNotFound;

    public async Task<Result<CustomerAddress>> CreateAsync(Guid customerId, AddressInput input, bool makeDefault, CancellationToken ct)
    {
        var details = Validate(input);
        if (!details.IsSuccess)
        {
            return details.Error;
        }

        var count = await Active(customerId).CountAsync(ct);
        if (count >= CustomerAssetErrors.MaxAddresses)
        {
            return CustomerAssetErrors.AddressLimit;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var address = CustomerAddress.Create(customerId, details.Value, clock.GetUtcNow());
        if (count == 0 || makeDefault)
        {
            await ClearDefaultAsync(customerId, address.Id, ct);
            address.SetDefault(true);
        }

        db.Add(address);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return address;
    }

    public async Task<Result<CustomerAddress>> UpdateAsync(Guid customerId, Guid id, AddressInput input, CancellationToken ct)
    {
        var address = await Active(customerId).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (address is null)
        {
            return CustomerAssetErrors.AddressNotFound;
        }

        var details = Validate(input);
        if (!details.IsSuccess)
        {
            return details.Error;
        }

        address.Update(details.Value, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return address;
    }

    public async Task<Result<CustomerAddress>> SetDefaultAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var address = await Active(customerId).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (address is null)
        {
            return CustomerAssetErrors.AddressNotFound;
        }

        await ClearDefaultAsync(customerId, address.Id, ct);
        address.SetDefault(true);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return address;
    }

    /// <summary>Soft-deletes the address. If it was the default, the oldest remaining address becomes default.</summary>
    public async Task<Result> RemoveAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var address = await Active(customerId).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (address is null)
        {
            return CustomerAssetErrors.AddressNotFound;
        }

        var wasDefault = address.IsDefault;
        address.Remove(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        if (wasDefault)
        {
            var next = await Active(customerId).OrderBy(a => a.CreatedAt).FirstOrDefaultAsync(ct);
            next?.SetDefault(true);
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private IQueryable<CustomerAddress> Active(Guid customerId) =>
        db.Set<CustomerAddress>().Where(a => a.CustomerId == customerId && a.RemovedAt == null);

    private Task<int> ClearDefaultAsync(Guid customerId, Guid keepId, CancellationToken ct) =>
        Active(customerId).Where(a => a.IsDefault && a.Id != keepId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false), ct);

    public static Result<AddressDetails> Validate(AddressInput input)
    {
        var label = TextNormalization.TrimToNull(input.Label);
        if (label is null || label.Length > 50)
        {
            return CustomerAssetErrors.AddressLabelInvalid;
        }

        if (input.Latitude is < -90 or > 90 || input.Longitude is < -180 or > 180
            || double.IsNaN(input.Latitude) || double.IsNaN(input.Longitude)
            || (input.Latitude == 0 && input.Longitude == 0))
        {
            return CustomerAssetErrors.AddressLocationInvalid;
        }

        string?[] shortFields = [input.Street, input.BuildingNumber, input.Floor, input.Apartment, input.Landmark, input.GateCode, input.ParkingDetails];
        if (shortFields.Any(f => f?.Trim().Length > 100) || input.AccessInstructions?.Trim().Length > 500)
        {
            return CustomerAssetErrors.AddressDetailsInvalid;
        }

        return new AddressDetails(
            label,
            input.Latitude,
            input.Longitude,
            TextNormalization.TrimToNull(input.Street),
            TextNormalization.TrimToNull(input.BuildingNumber),
            TextNormalization.TrimToNull(input.Floor),
            TextNormalization.TrimToNull(input.Apartment),
            TextNormalization.TrimToNull(input.Landmark),
            TextNormalization.TrimToNull(input.AccessInstructions),
            TextNormalization.TrimToNull(input.GateCode),
            TextNormalization.TrimToNull(input.ParkingDetails));
    }
}
