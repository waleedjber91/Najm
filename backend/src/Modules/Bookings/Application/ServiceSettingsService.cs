using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Domain;

namespace Najm.Modules.Bookings.Application;

public sealed class ServiceSettingsService(NajmDbContext db, TimeProvider clock)
{
    /// <summary>The settings row, created with defaults on first use.</summary>
    public async Task<ServiceSettings> GetAsync(CancellationToken ct)
    {
        var settings = await db.Set<ServiceSettings>().SingleOrDefaultAsync(s => s.Id == ServiceSettings.SingletonId, ct);
        if (settings is not null)
        {
            return settings;
        }

        settings = ServiceSettings.CreateDefault(clock.GetUtcNow());
        db.Add(settings);
        try
        {
            await db.SaveChangesAsync(ct);
            return settings;
        }
        catch (DbUpdateException)
        {
            db.Entry(settings).State = EntityState.Detached;
            return await db.Set<ServiceSettings>().SingleAsync(s => s.Id == ServiceSettings.SingletonId, ct);
        }
    }

    public async Task<Result<ServiceSettings>> UpdateAsync(ServiceSettingsValues values, CancellationToken ct)
    {
        if (!ServiceSettings.IsValid(values))
        {
            return JobErrors.SettingsInvalid;
        }

        var settings = await GetAsync(ct);
        settings.Update(values, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return settings;
    }
}
