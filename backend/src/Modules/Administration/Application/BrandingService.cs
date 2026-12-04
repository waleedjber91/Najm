using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Administration.Domain;

namespace Najm.Modules.Administration.Application;

public sealed class BrandingService(NajmDbContext db, TimeProvider clock)
{
    /// <summary>The saved branding, or the defaults.</summary>
    public async Task<BrandingSettings> GetAsync(CancellationToken ct) =>
        await db.Set<BrandingSettings>().AsNoTracking().SingleOrDefaultAsync(ct) ?? BrandingSettings.Defaults();

    public async Task<Result<BrandingSettings>> UpdateAsync(BrandingValues input, Guid actor, CancellationToken ct)
    {
        var values = new BrandingValues(
            TextNormalization.TrimToNull(input.AppNameEn),
            TextNormalization.TrimToNull(input.AppNameAr),
            TextNormalization.TrimToNull(input.PrimaryColor),
            TextNormalization.TrimToNull(input.LogoUrl),
            TextNormalization.TrimToNull(input.DefaultLanguage)?.ToLowerInvariant());
        if (BrandingSettings.Problem(values) is { } field)
        {
            return AdministrationErrors.BrandingInvalid(field);
        }

        var settings = await db.Set<BrandingSettings>().SingleOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = BrandingSettings.Defaults();
            db.Add(settings);
        }

        settings.Update(values, actor, clock.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return AdministrationErrors.ConcurrentChange;
        }

        return settings;
    }
}
