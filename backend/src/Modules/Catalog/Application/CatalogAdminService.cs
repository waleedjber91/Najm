using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Application;

public sealed record VehicleModelInput(Guid MakeId, string? NameEn, string? NameAr, int SortOrder, bool IsActive);

public sealed record OfferingInput(
    string? NameEn,
    string? NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int SortOrder,
    bool IsActive,
    IReadOnlyList<PriceInput>? Prices);

public sealed record PackageInput(
    Guid CategoryId,
    OfferingInput Offering,
    string? ImageUrl,
    IReadOnlyList<PackageFeature>? Features);

/// <summary>Admin management of vehicle models, packages and extras.</summary>
public sealed class CatalogAdminService(NajmDbContext db, TimeProvider clock)
{
    // ---- Vehicle models (scoped to a make) ----

    public Task<List<VehicleModel>> ListModelsAsync(Guid? makeId, CancellationToken ct) =>
        db.Set<VehicleModel>().AsNoTracking()
            .Where(m => makeId == null || m.MakeId == makeId)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.NameEn)
            .ToListAsync(ct);

    public Task<VehicleModel?> FindModelAsync(Guid id, CancellationToken ct) =>
        db.Set<VehicleModel>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, ct);

    public async Task<Result<VehicleModel>> SaveModelAsync(Guid? id, VehicleModelInput input, CancellationToken ct)
    {
        VehicleModel? model = null;
        if (id is not null)
        {
            model = await db.Set<VehicleModel>().SingleOrDefaultAsync(m => m.Id == id, ct);
            if (model is null)
            {
                return CatalogErrors.NotFound;
            }
        }

        var fields = CatalogValidation.Lookup(input.NameEn, input.NameAr, input.SortOrder, input.IsActive);
        if (!fields.IsSuccess)
        {
            return fields.Error;
        }

        if (!await db.Set<VehicleMake>().AnyAsync(m => m.Id == input.MakeId, ct))
        {
            return CatalogErrors.VehicleMakeInvalid;
        }

        var en = fields.Value.NameEn.ToUpperInvariant();
        #pragma warning disable CA1304, CA1311, CA1862 // Runs in PostgreSQL as upper(); culture does not apply.
        var duplicate = await db.Set<VehicleModel>().AnyAsync(
            m => m.Id != id && m.MakeId == input.MakeId && m.NameEn.ToUpper() == en, ct);
        #pragma warning restore CA1304, CA1311, CA1862
        if (duplicate)
        {
            return CatalogErrors.NameDuplicate;
        }

        var now = clock.GetUtcNow();
        if (model is null)
        {
            model = VehicleModel.Create(input.MakeId, fields.Value, now);
            db.Add(model);
        }
        else
        {
            model.Update(input.MakeId, fields.Value, now);
        }

        await db.SaveChangesAsync(ct);
        return model;
    }

    // ---- Packages ----

    public Task<List<ServicePackage>> ListPackagesAsync(CancellationToken ct) =>
        db.Set<ServicePackage>().AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.NameEn).ToListAsync(ct);

    public Task<ServicePackage?> FindPackageAsync(Guid id, CancellationToken ct) =>
        db.Set<ServicePackage>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Result<ServicePackage>> SavePackageAsync(Guid? id, PackageInput input, CancellationToken ct)
    {
        ServicePackage? package = null;
        if (id is not null)
        {
            package = await db.Set<ServicePackage>().SingleOrDefaultAsync(p => p.Id == id, ct);
            if (package is null)
            {
                return CatalogErrors.NotFound;
            }
        }

        var offering = await ValidateOfferingAsync(input.Offering, ct);
        if (!offering.IsSuccess)
        {
            return offering.Error;
        }

        var features = CatalogValidation.Features(input.Features);
        if (!features.IsSuccess)
        {
            return features.Error;
        }

        var imageUrl = CatalogValidation.ImageUrl(input.ImageUrl);
        if (!imageUrl.IsSuccess)
        {
            return imageUrl.Error;
        }

        if (!await db.Set<ServiceCategory>().AnyAsync(c => c.Id == input.CategoryId, ct))
        {
            return CatalogErrors.ServiceCategoryInvalid;
        }

        var (content, prices) = offering.Value;
        var now = clock.GetUtcNow();
        if (package is null)
        {
            package = ServicePackage.Create(input.CategoryId, content, imageUrl.Value, features.Value, prices, now);
            db.Add(package);
        }
        else
        {
            package.Update(input.CategoryId, content, imageUrl.Value, features.Value, prices, now);
        }

        await db.SaveChangesAsync(ct);
        return package;
    }

    // ---- Extras ----

    public Task<List<ServiceExtra>> ListExtrasAsync(CancellationToken ct) =>
        db.Set<ServiceExtra>().AsNoTracking().OrderBy(e => e.SortOrder).ThenBy(e => e.NameEn).ToListAsync(ct);

    public Task<ServiceExtra?> FindExtraAsync(Guid id, CancellationToken ct) =>
        db.Set<ServiceExtra>().AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct);

    public async Task<Result<ServiceExtra>> SaveExtraAsync(Guid? id, OfferingInput input, CancellationToken ct)
    {
        ServiceExtra? extra = null;
        if (id is not null)
        {
            extra = await db.Set<ServiceExtra>().SingleOrDefaultAsync(e => e.Id == id, ct);
            if (extra is null)
            {
                return CatalogErrors.NotFound;
            }
        }

        var offering = await ValidateOfferingAsync(input, ct);
        if (!offering.IsSuccess)
        {
            return offering.Error;
        }

        var (content, prices) = offering.Value;
        var now = clock.GetUtcNow();
        if (extra is null)
        {
            extra = ServiceExtra.Create(content, prices, now);
            db.Add(extra);
        }
        else
        {
            extra.Update(content, prices, now);
        }

        await db.SaveChangesAsync(ct);
        return extra;
    }

    private async Task<Result<(OfferingContent Content, IReadOnlyList<PriceInput> Prices)>> ValidateOfferingAsync(
        OfferingInput input, CancellationToken ct)
    {
        var content = CatalogValidation.Content(
            input.NameEn, input.NameAr, input.DescriptionEn, input.DescriptionAr, input.SortOrder, input.IsActive);
        if (!content.IsSuccess)
        {
            return content.Error;
        }

        var prices = CatalogValidation.Prices(input.Prices);
        if (!prices.IsSuccess)
        {
            return prices.Error;
        }

        var categoryIds = prices.Value.Select(p => p.VehicleCategoryId).ToList();
        var known = await db.Set<VehicleCategory>().CountAsync(c => categoryIds.Contains(c.Id), ct);
        if (known != categoryIds.Count)
        {
            return CatalogErrors.PriceVehicleCategoryInvalid;
        }

        return (content.Value, prices.Value);
    }
}
