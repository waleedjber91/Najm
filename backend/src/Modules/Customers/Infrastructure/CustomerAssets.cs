using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Contracts;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Customers.Domain;

namespace Najm.Modules.Customers.Infrastructure;

internal sealed class CustomerAssets(NajmDbContext db, IVehicleCatalog catalog) : ICustomerAssets
{
    private static readonly LocalizedText Unknown = new(string.Empty, string.Empty);

    public async Task<IReadOnlyList<CustomerVehicleInfo>> GetVehiclesAsync(
        Guid customerId, IReadOnlyCollection<Guid> vehicleIds, CancellationToken ct)
    {
        var vehicles = await db.Set<CustomerVehicle>().AsNoTracking()
            .Where(v => v.CustomerId == customerId && v.RemovedAt == null && vehicleIds.Contains(v.Id))
            .ToListAsync(ct);
        var names = await catalog.GetNamesAsync(
            vehicles.SelectMany(v => new[] { v.VehicleCategoryId, v.MakeId, v.ModelId, v.ColorId }).Distinct().ToList(), ct);
        LocalizedText Name(Guid id) => names.TryGetValue(id, out var name) ? name : Unknown;

        return vehicles
            .Select(v => new CustomerVehicleInfo(
                v.Id, v.VehicleCategoryId, Name(v.VehicleCategoryId), Name(v.MakeId), Name(v.ModelId), Name(v.ColorId), v.Year, v.PlateNumber, v.MakeId))
            .ToList();
    }

    public async Task<CustomerAddressInfo?> GetAddressAsync(Guid customerId, Guid addressId, CancellationToken ct)
    {
        var a = await db.Set<CustomerAddress>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == addressId && x.CustomerId == customerId && x.RemovedAt == null, ct);
        return a is null
            ? null
            : new CustomerAddressInfo(
                a.Id, a.Label, a.Latitude, a.Longitude, a.Street, a.BuildingNumber, a.Floor, a.Apartment,
                a.Landmark, a.AccessInstructions, a.GateCode, a.ParkingDetails);
    }

    public async Task<IReadOnlyDictionary<Guid, CustomerProfileInfo>> GetProfilesAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken ct)
    {
        if (customerIds.Count == 0)
        {
            return new Dictionary<Guid, CustomerProfileInfo>();
        }

        return await db.Set<CustomerProfile>().AsNoTracking()
            .Where(p => customerIds.Contains(p.UserId))
            .ToDictionaryAsync(p => p.UserId, p => new CustomerProfileInfo(p.UserId, p.FullName, p.PreferredLanguage), ct);
    }

    public async Task<IReadOnlyList<Guid>> FindByNameAsync(string name, int limit, CancellationToken ct)
    {
        var pattern = $"%{name.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
        return await db.Set<CustomerProfile>().AsNoTracking()
            .Where(p => p.FullName != null && EF.Functions.ILike(p.FullName, pattern))
            .OrderBy(p => p.FullName)
            .Select(p => p.UserId)
            .Take(limit)
            .ToListAsync(ct);
    }
}
