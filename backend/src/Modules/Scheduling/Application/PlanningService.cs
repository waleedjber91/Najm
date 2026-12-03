using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Scheduling.Domain;

namespace Najm.Modules.Scheduling.Application;

/// <summary>Everything needed to plan jobs on one local business date.</summary>
public sealed record PlanningDay(
    DateOnly Date,
    TimeRange LocalDay,
    bool IsClosed,
    DayHours Hours,
    IReadOnlyList<EmployeeSchedule> Employees);

/// <summary>Loads planning data and applies the booking-window rules shared by availability and reservation.</summary>
public sealed class PlanningService(NajmDbContext db, IEmployeeRoster roster, BusinessTime time)
{
    public async Task<PlanningDay> LoadDayAsync(DateOnly date, SchedulingSettings settings, CancellationToken ct)
    {
        var day = new TimeRange(time.ToUtc(date, TimeOnly.MinValue), time.ToUtc(date.AddDays(1), TimeOnly.MinValue));
        var isClosed = await db.Set<BusinessClosure>().AnyAsync(c => c.StartDate <= date && date <= c.EndDate, ct);
        var hours = settings.HoursFor(date.DayOfWeek);

        var working = await roster.GetWorkingTimeAsync(day, ct);
        if (working.Count == 0)
        {
            return new PlanningDay(date, day, isClosed, hours, []);
        }

        // Reserved jobs anywhere inside the relevant shifts (they may start the previous evening).
        var span = new TimeRange(
            working.SelectMany(w => w.Windows).Min(w => w.Start),
            working.SelectMany(w => w.Windows).Max(w => w.End));
        var employeeIds = working.Select(w => w.EmployeeId).ToList();
        var jobs = await db.Set<EmployeeReservation>().AsNoTracking()
            .Where(r => r.ReleasedAt == null && employeeIds.Contains(r.EmployeeId))
            .Where(r => r.StartsAt < span.End && span.Start < r.EndsAt)
            .Select(r => new { r.EmployeeId, r.StartsAt, r.EndsAt, r.Latitude, r.Longitude })
            .ToListAsync(ct);

        var schedules = working
            .Select(w => new EmployeeSchedule(
                w.EmployeeId,
                w.Windows,
                jobs.Where(j => j.EmployeeId == w.EmployeeId)
                    .Select(j => new BookedJob(new TimeRange(j.StartsAt, j.EndsAt), new GeoLocation(j.Latitude, j.Longitude)))
                    .ToList()))
            .ToList();

        return new PlanningDay(date, day, isClosed, hours, schedules);
    }

    /// <summary>Whether <paramref name="date"/> is within today … today + horizon (business time zone).</summary>
    public bool IsWithinHorizon(DateOnly date, SchedulingSettings settings, DateTimeOffset now)
    {
        var today = time.LocalDate(now);
        return date >= today && date <= today.AddDays(settings.BookingHorizonDays);
    }

    /// <summary>The bookable fixed start times (UTC) on the day for a job of the given length, ignoring capacity.</summary>
    public IEnumerable<TimeRange> CandidateJobs(PlanningDay day, SchedulingSettings settings, int durationMinutes, DateTimeOffset now)
    {
        if (day.IsClosed)
        {
            return [];
        }

        var earliest = now.AddMinutes(settings.MinimumLeadTimeMinutes);
        return SlotPlanner.StartTimes(day.Hours, settings.SlotIntervalMinutes, durationMinutes)
            .Select(start => time.ToUtc(day.Date, start))
            .Where(start => start >= earliest)
            .Select(start => new TimeRange(start, start.AddMinutes(durationMinutes)));
    }
}
