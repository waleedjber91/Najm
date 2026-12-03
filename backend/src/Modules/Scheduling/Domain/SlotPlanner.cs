using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Scheduling.Domain;

public readonly record struct GeoLocation(double Latitude, double Longitude);

public sealed record BookedJob(TimeRange Time, GeoLocation Location);

/// <summary>An employee's working windows and already-reserved jobs around the day being planned.</summary>
public sealed record EmployeeSchedule(Guid EmployeeId, IReadOnlyList<TimeRange> WorkingWindows, IReadOnlyList<BookedJob> Jobs)
{
    /// <summary>Booked minutes inside <paramref name="range"/>; used to spread work evenly.</summary>
    public double BookedMinutes(TimeRange range) =>
        Jobs.Where(j => j.Time.Overlaps(range)).Sum(j => j.Time.Duration.TotalMinutes);
}

public static class TravelEstimator
{
    private const double EarthRadiusKm = 6371.0;

    public static double DistanceKm(GeoLocation a, GeoLocation b)
    {
        static double Rad(double degrees) => degrees * Math.PI / 180;
        var dLat = Rad(b.Latitude - a.Latitude);
        var dLng = Rad(b.Longitude - a.Longitude);
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
                + (Math.Cos(Rad(a.Latitude)) * Math.Cos(Rad(b.Latitude)) * Math.Pow(Math.Sin(dLng / 2), 2));
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(h));
    }

    /// <summary>Estimated driving minutes, never below the configured minimum.</summary>
    public static int Minutes(GeoLocation from, GeoLocation to, TravelRules rules)
    {
        var minutes = DistanceKm(from, to) * rules.RoadDistanceFactor / rules.AverageSpeedKmh * 60;
        return Math.Max(rules.MinimumTravelMinutes, (int)Math.Ceiling(minutes));
    }
}

/// <summary>
/// Deterministic, deliberately simple eligibility and assignment rules (no route optimization).
/// </summary>
public static class SlotPlanner
{
    /// <summary>
    /// An employee can take a job if it fits inside one working window, overlaps no reserved job, and the
    /// neighbouring jobs in that window leave enough time to drive (estimate + buffer, within the max travel time).
    /// </summary>
    public static bool CanTake(EmployeeSchedule employee, TimeRange job, GeoLocation location, TravelRules rules)
    {
        var window = employee.WorkingWindows.FirstOrDefault(w => w.Contains(job));
        if (window == default)
        {
            return false;
        }

        BookedJob? previous = null;
        BookedJob? next = null;
        foreach (var booked in employee.Jobs)
        {
            if (booked.Time.Overlaps(job))
            {
                return false;
            }

            if (!booked.Time.Overlaps(window))
            {
                continue; // Different shift: the employee does not drive straight from it.
            }

            if (booked.Time.End <= job.Start && (previous is null || booked.Time.End > previous.Time.End))
            {
                previous = booked;
            }
            else if (booked.Time.Start >= job.End && (next is null || booked.Time.Start < next.Time.Start))
            {
                next = booked;
            }
        }

        return (previous is null || Reachable(previous.Location, location, job.Start - previous.Time.End, rules))
               && (next is null || Reachable(location, next.Location, next.Time.Start - job.End, rules));
    }

    /// <summary>The eligible employee with the least booked time that day; ties broken by employee id.</summary>
    public static EmployeeSchedule? ChooseEmployee(
        IEnumerable<EmployeeSchedule> employees, TimeRange job, GeoLocation location, TravelRules rules, TimeRange workloadDay) =>
        employees
            .Where(e => CanTake(e, job, location, rules))
            .OrderBy(e => e.BookedMinutes(workloadDay))
            .ThenBy(e => e.EmployeeId)
            .FirstOrDefault();

    /// <summary>Fixed appointment start times for a day: opening + n × interval, finishing by closing time.</summary>
    public static IEnumerable<TimeOnly> StartTimes(DayHours hours, int intervalMinutes, int durationMinutes)
    {
        if (!hours.IsOpen)
        {
            yield break;
        }

        var close = hours.ClosesAt.ToTimeSpan();
        for (var start = hours.OpensAt.ToTimeSpan(); start + TimeSpan.FromMinutes(durationMinutes) <= close; start += TimeSpan.FromMinutes(intervalMinutes))
        {
            yield return TimeOnly.FromTimeSpan(start);
        }
    }

    private static bool Reachable(GeoLocation from, GeoLocation to, TimeSpan gap, TravelRules rules)
    {
        var travel = TravelEstimator.Minutes(from, to, rules);
        return travel <= rules.MaximumTravelMinutes && gap >= TimeSpan.FromMinutes(travel + rules.BufferMinutes);
    }
}
