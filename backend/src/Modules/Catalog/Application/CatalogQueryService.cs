using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Application;

/// <summary>A catalog item plus the active vehicle categories its prices may refer to.</summary>
public sealed record PricedOfferings<T>(IReadOnlyList<T> Items, IReadOnlyDictionary<Guid, VehicleCategory> VehicleCategories)
    where T : ServiceOffering;

/// <summary>Public (guest-visible) catalog reads. Only active items are returned.</summary>
public sealed class CatalogQueryService(NajmDbContext db)
{
    public Task<List<T>> ActiveLookupsAsync<T>(CancellationToken ct) where T : LookupItem =>
        db.Set<T>().AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.NameEn)
            .ToListAsync(ct);

    public Task<List<VehicleModel>> ActiveModelsAsync(Guid makeId, CancellationToken ct) =>
        db.Set<VehicleModel>().AsNoTracking()
            .Where(m => m.IsActive && m.MakeId == makeId && db.Set<VehicleMake>().Any(make => make.Id == makeId && make.IsActive))
            .OrderBy(m => m.SortOrder).ThenBy(m => m.NameEn)
            .ToListAsync(ct);

    public async Task<PricedOfferings<ServicePackage>> PackagesAsync(
        Guid? categoryId, Guid? vehicleCategoryId, Guid? packageId, CancellationToken ct)
    {
        var activeCategories = db.Set<ServiceCategory>().Where(c => c.IsActive).Select(c => c.Id);
        var packages = await db.Set<ServicePackage>().AsNoTracking()
            .Where(p => p.IsActive && activeCategories.Contains(p.CategoryId))
            .Where(p => categoryId == null || p.CategoryId == categoryId)
            .Where(p => packageId == null || p.Id == packageId)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.NameEn)
            .ToListAsync(ct);

        return await WithVehicleCategoriesAsync(packages, vehicleCategoryId, ct);
    }

    public async Task<PricedOfferings<ServiceExtra>> ExtrasAsync(Guid? vehicleCategoryId, CancellationToken ct)
    {
        var extras = await db.Set<ServiceExtra>().AsNoTracking()
            .Where(e => e.IsActive)
            .OrderBy(e => e.SortOrder).ThenBy(e => e.NameEn)
            .ToListAsync(ct);

        return await WithVehicleCategoriesAsync(extras, vehicleCategoryId, ct);
    }

    /// <summary>
    /// Keeps only prices for active vehicle categories. With <paramref name="vehicleCategoryId"/>, keeps only
    /// items priced for that category (an item without a price for the vehicle cannot be booked for it).
    /// </summary>
    private async Task<PricedOfferings<T>> WithVehicleCategoriesAsync<T>(
        List<T> items, Guid? vehicleCategoryId, CancellationToken ct) where T : ServiceOffering
    {
        var vehicleCategories = await db.Set<VehicleCategory>().AsNoTracking()
            .Where(v => v.IsActive && (vehicleCategoryId == null || v.Id == vehicleCategoryId))
            .ToDictionaryAsync(v => v.Id, ct);

        var visible = items
            .Where(i => i.Prices.Any(p => vehicleCategories.ContainsKey(p.VehicleCategoryId)))
            .ToList();

        return new PricedOfferings<T>(visible, vehicleCategories);
    }
}
