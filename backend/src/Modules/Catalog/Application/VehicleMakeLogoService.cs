using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Storage;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Application;

/// <summary>Uploads, replaces and removes a vehicle make's logo.</summary>
public sealed class VehicleMakeLogoService(NajmDbContext db, IFileStorage storage, TimeProvider clock)
{
    public async Task<Result<VehicleMake>> SetAsync(Guid makeId, Stream content, CancellationToken ct)
    {
        var make = await db.Set<VehicleMake>().SingleOrDefaultAsync(m => m.Id == makeId, ct);
        if (make is null)
        {
            return CatalogErrors.NotFound;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > VehicleMakeLogos.MaxBytes)
            {
                return CatalogErrors.LogoTooLarge;
            }

            buffer.Write(chunk, 0, read);
        }

        // HEIC is left out: browsers and the apps cannot all show it.
        if (ImageSniffer.Detect(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 32))) is not { } type
            || type.Extension == "heic")
        {
            return CatalogErrors.LogoInvalid;
        }

        var now = clock.GetUtcNow();
        var key = VehicleMakeLogos.Key(make.Id, Guid.CreateVersion7(now), type.Extension);
        buffer.Position = 0;
        await storage.SaveAsync(key, buffer, ct);

        var previous = make.LogoKey;
        make.SetLogo(key, now);
        await db.SaveChangesAsync(ct);
        await DeleteQuietlyAsync(previous);
        return make;
    }

    public async Task<Result<VehicleMake>> RemoveAsync(Guid makeId, CancellationToken ct)
    {
        var make = await db.Set<VehicleMake>().SingleOrDefaultAsync(m => m.Id == makeId, ct);
        if (make is null)
        {
            return CatalogErrors.NotFound;
        }

        var previous = make.LogoKey;
        if (previous is not null)
        {
            make.SetLogo(null, clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
            await DeleteQuietlyAsync(previous);
        }

        return make;
    }

    /// <summary>The old file is only clean-up: the make already points at the new one.</summary>
    private async Task DeleteQuietlyAsync(string? key)
    {
        if (key is null)
        {
            return;
        }

        try
        {
            await storage.DeleteAsync(key, CancellationToken.None);
        }
        catch (IOException)
        {
        }
    }
}
