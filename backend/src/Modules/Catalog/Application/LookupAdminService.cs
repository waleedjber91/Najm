using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Application;

public sealed record LookupInput(string? NameEn, string? NameAr, int SortOrder, bool IsActive);

/// <summary>Admin create/update/list for simple bilingual lookups (names must be unique per list).</summary>
public sealed class LookupAdminService<T>(NajmDbContext db, TimeProvider clock)
    where T : LookupItem, ICreatableLookup<T>
{
    public Task<List<T>> ListAsync(CancellationToken ct) =>
        db.Set<T>().AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.NameEn).ToListAsync(ct);

    public Task<T?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<T>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    public async Task<Result<T>> CreateAsync(LookupInput input, CancellationToken ct)
    {
        var fields = CatalogValidation.Lookup(input.NameEn, input.NameAr, input.SortOrder, input.IsActive);
        if (!fields.IsSuccess)
        {
            return fields.Error;
        }

        if (await NameTakenAsync(fields.Value, null, ct))
        {
            return CatalogErrors.NameDuplicate;
        }

        var item = T.Create(fields.Value, clock.GetUtcNow());
        db.Add(item);
        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task<Result<T>> UpdateAsync(Guid id, LookupInput input, CancellationToken ct)
    {
        var item = await db.Set<T>().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null)
        {
            return CatalogErrors.NotFound;
        }

        var fields = CatalogValidation.Lookup(input.NameEn, input.NameAr, input.SortOrder, input.IsActive);
        if (!fields.IsSuccess)
        {
            return fields.Error;
        }

        if (await NameTakenAsync(fields.Value, id, ct))
        {
            return CatalogErrors.NameDuplicate;
        }

        item.Apply(fields.Value, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return item;
    }

    private Task<bool> NameTakenAsync(LookupFields fields, Guid? exceptId, CancellationToken ct)
    {
        var en = fields.NameEn.ToUpperInvariant();
        #pragma warning disable CA1304, CA1311, CA1862 // Runs in PostgreSQL as upper(); culture does not apply.
        return db.Set<T>().AnyAsync(
            x => x.Id != exceptId && (x.NameEn.ToUpper() == en || x.NameAr == fields.NameAr), ct);
        #pragma warning restore CA1304, CA1311, CA1862
    }
}
