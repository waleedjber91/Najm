namespace Najm.Modules.Scheduling.Domain;

public sealed record DayHours(DayOfWeek Day, bool IsOpen, TimeOnly OpensAt, TimeOnly ClosesAt);

/// <summary>Simple travel model: straight-line distance × road factor ÷ average speed, plus a buffer between jobs.</summary>
public sealed record TravelRules(
    int BufferMinutes,
    double AverageSpeedKmh,
    double RoadDistanceFactor,
    int MinimumTravelMinutes,
    int MaximumTravelMinutes);

/// <summary>
/// Operational booking rules (single row). Same rules for every active service area in the MVP.
/// All values are admin-configurable; defaults follow the blueprint.
/// </summary>
public sealed class SchedulingSettings
{
    public const int SingletonId = 1;

    private SchedulingSettings() { }

    public int Id { get; private set; }

    /// <summary>One entry per weekday.</summary>
    public List<DayHours> WeeklyHours { get; private set; } = [];

    /// <summary>Fixed appointment start times are opening time + n × interval.</summary>
    public int SlotIntervalMinutes { get; private set; }

    public int MinimumLeadTimeMinutes { get; private set; }

    public int BookingHorizonDays { get; private set; }

    public int BufferMinutes { get; private set; }

    public double AverageSpeedKmh { get; private set; }

    public double RoadDistanceFactor { get; private set; }

    public int MinimumTravelMinutes { get; private set; }

    public int MaximumTravelMinutes { get; private set; }

    /// <summary>Customers may cancel/reschedule in the app only while more than this remains before the appointment.</summary>
    public int CustomerChangeCutoffMinutes { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public TravelRules Travel => new(BufferMinutes, AverageSpeedKmh, RoadDistanceFactor, MinimumTravelMinutes, MaximumTravelMinutes);

    public DayHours HoursFor(DayOfWeek day) =>
        WeeklyHours.FirstOrDefault(h => h.Day == day) ?? new DayHours(day, false, TimeOnly.MinValue, TimeOnly.MinValue);

    public static SchedulingSettings CreateDefault(DateTimeOffset now) => new()
    {
        Id = SingletonId,
        WeeklyHours = Enum.GetValues<DayOfWeek>().Select(d => new DayHours(d, true, new TimeOnly(10, 0), new TimeOnly(20, 0))).ToList(),
        SlotIntervalMinutes = 60,
        MinimumLeadTimeMinutes = 60,
        BookingHorizonDays = 14,
        BufferMinutes = 10,
        AverageSpeedKmh = 25,
        RoadDistanceFactor = 1.4,
        MinimumTravelMinutes = 5,
        MaximumTravelMinutes = 45,
        CustomerChangeCutoffMinutes = 120,
        UpdatedAt = now,
    };

    public void Update(SchedulingSettingsValues values, DateTimeOffset now)
    {
        WeeklyHours = [.. values.WeeklyHours.OrderBy(h => h.Day)];
        SlotIntervalMinutes = values.SlotIntervalMinutes;
        MinimumLeadTimeMinutes = values.MinimumLeadTimeMinutes;
        BookingHorizonDays = values.BookingHorizonDays;
        BufferMinutes = values.Travel.BufferMinutes;
        AverageSpeedKmh = values.Travel.AverageSpeedKmh;
        RoadDistanceFactor = values.Travel.RoadDistanceFactor;
        MinimumTravelMinutes = values.Travel.MinimumTravelMinutes;
        MaximumTravelMinutes = values.Travel.MaximumTravelMinutes;
        CustomerChangeCutoffMinutes = values.CustomerChangeCutoffMinutes;
        UpdatedAt = now;
    }
}

public sealed record SchedulingSettingsValues(
    IReadOnlyList<DayHours> WeeklyHours,
    int SlotIntervalMinutes,
    int MinimumLeadTimeMinutes,
    int BookingHorizonDays,
    TravelRules Travel,
    int CustomerChangeCutoffMinutes = 120);

/// <summary>Whole local dates when no bookings are offered (holidays, exceptional closures).</summary>
public sealed class BusinessClosure
{
    private BusinessClosure() { }

    public Guid Id { get; private set; }

    public DateOnly StartDate { get; private set; }

    /// <summary>Inclusive.</summary>
    public DateOnly EndDate { get; private set; }

    public string Reason { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public bool Covers(DateOnly date) => StartDate <= date && date <= EndDate;

    public static BusinessClosure Create(DateOnly start, DateOnly end, string reason, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        StartDate = start,
        EndDate = end,
        Reason = reason,
        CreatedAt = now,
    };
}
