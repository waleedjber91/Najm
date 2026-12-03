using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Scheduling.Domain;

namespace Najm.Modules.Scheduling.Application;

public sealed class SchedulingSettingsService(NajmDbContext db, TimeProvider clock)
{
    /// <summary>The settings row, created with defaults on first use.</summary>
    public async Task<SchedulingSettings> GetAsync(CancellationToken ct)
    {
        var settings = await db.Set<SchedulingSettings>().SingleOrDefaultAsync(s => s.Id == SchedulingSettings.SingletonId, ct);
        if (settings is not null)
        {
            return settings;
        }

        settings = SchedulingSettings.CreateDefault(clock.GetUtcNow());
        db.Add(settings);
        try
        {
            await db.SaveChangesAsync(ct);
            return settings;
        }
        catch (DbUpdateException)
        {
            // Created concurrently by another request.
            db.Entry(settings).State = EntityState.Detached;
            return await db.Set<SchedulingSettings>().SingleAsync(s => s.Id == SchedulingSettings.SingletonId, ct);
        }
    }

    public async Task<Result<SchedulingSettings>> UpdateAsync(SchedulingSettingsValues values, CancellationToken ct)
    {
        if (!IsValid(values))
        {
            return SchedulingErrors.SettingsInvalid;
        }

        var settings = await GetAsync(ct);
        settings.Update(values, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return settings;
    }

    public Task<List<BusinessClosure>> ListClosuresAsync(CancellationToken ct) =>
        db.Set<BusinessClosure>().AsNoTracking().OrderBy(c => c.StartDate).ToListAsync(ct);

    public async Task<Result<BusinessClosure>> CreateClosureAsync(DateOnly start, DateOnly end, string? reason, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(reason);
        if (end < start || end.DayNumber - start.DayNumber > 366 || cleaned is null || cleaned.Length > 200)
        {
            return SchedulingErrors.ClosureInvalid;
        }

        var closure = BusinessClosure.Create(start, end, cleaned, clock.GetUtcNow());
        db.Add(closure);
        await db.SaveChangesAsync(ct);
        return closure;
    }

    public async Task<Result> DeleteClosureAsync(Guid id, CancellationToken ct)
    {
        var deleted = await db.Set<BusinessClosure>().Where(c => c.Id == id).ExecuteDeleteAsync(ct);
        return deleted == 0 ? SchedulingErrors.ClosureNotFound : Result.Success();
    }

    public static bool IsValid(SchedulingSettingsValues v)
    {
        var hoursValid = v.WeeklyHours.Count == 7
                         && v.WeeklyHours.Select(h => h.Day).Distinct().Count() == 7
                         && v.WeeklyHours.All(h => !h.IsOpen || h.OpensAt < h.ClosesAt);
        var t = v.Travel;
        return hoursValid
               && v.SlotIntervalMinutes is >= 5 and <= 240
               && v.MinimumLeadTimeMinutes is >= 0 and <= 1440
               && v.BookingHorizonDays is >= 1 and <= 60
               && v.CustomerChangeCutoffMinutes is >= 0 and <= 2880
               && t.BufferMinutes is >= 0 and <= 120
               && t.AverageSpeedKmh is >= 5 and <= 120
               && t.RoadDistanceFactor is >= 1 and <= 3
               && t.MinimumTravelMinutes is >= 0 and <= 120
               && t.MaximumTravelMinutes >= t.MinimumTravelMinutes && t.MaximumTravelMinutes <= 240;
    }
}
