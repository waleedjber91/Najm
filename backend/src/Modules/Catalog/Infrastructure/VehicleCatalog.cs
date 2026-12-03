using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Application;
using Najm.Modules.Catalog.Contracts;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Infrastructure;

internal sealed class VehicleCatalog(NajmDbContext db) : IVehicleCatalog
{
    public async Task<Error?> ValidateAsync(VehicleSpec spec, VehicleSpec? current, CancellationToken ct)
    {
        if (!await IsSelectableAsync<VehicleCategory>(spec.VehicleCategoryId, current?.VehicleCategoryId, ct))
        {
            return CatalogErrors.VehicleCategoryInvalid;
        }

        if (!await IsSelectableAsync<VehicleMake>(spec.MakeId, current?.MakeId, ct))
        {
            return CatalogErrors.VehicleMakeInvalid;
        }

        var model = await db.Set<VehicleModel>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == spec.ModelId, ct);
        if (model is null || model.MakeId != spec.MakeId || (!model.IsActive && model.Id != current?.ModelId))
        {
            return CatalogErrors.VehicleModelInvalid;
        }

        if (!await IsSelectableAsync<VehicleColor>(spec.ColorId, current?.ColorId, ct))
        {
            return CatalogErrors.VehicleColorInvalid;
        }

        return null;
    }

    public async Task<IReadOnlyDictionary<Guid, LocalizedText>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var names = new Dictionary<Guid, LocalizedText>();
        await AddNamesAsync<VehicleCategory>(ids, names, ct);
        await AddNamesAsync<VehicleMake>(ids, names, ct);
        await AddNamesAsync<VehicleModel>(ids, names, ct);
        await AddNamesAsync<VehicleColor>(ids, names, ct);
        return names;
    }

    private Task<bool> IsSelectableAsync<T>(Guid id, Guid? currentId, CancellationToken ct) where T : LookupItem =>
        db.Set<T>().AnyAsync(x => x.Id == id && (x.IsActive || x.Id == currentId), ct);

    private async Task AddNamesAsync<T>(IReadOnlyCollection<Guid> ids, Dictionary<Guid, LocalizedText> names, CancellationToken ct)
        where T : LookupItem
    {
        var rows = await db.Set<T>().AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.NameEn, x.NameAr })
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            names[row.Id] = new LocalizedText(row.NameEn, row.NameAr);
        }
    }
}
