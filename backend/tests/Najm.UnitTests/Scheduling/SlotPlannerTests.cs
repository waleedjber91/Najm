using Najm.BuildingBlocks.Domain;
using Najm.Modules.Scheduling.Application;
using Najm.Modules.Scheduling.Domain;

namespace Najm.UnitTests.Scheduling;

public class SlotPlannerTests
{
    private static readonly TravelRules Rules = new(BufferMinutes: 10, AverageSpeedKmh: 25, RoadDistanceFactor: 1.4, MinimumTravelMinutes: 5, MaximumTravelMinutes: 45);
    private static readonly GeoLocation Abdoun = new(31.95, 35.88);
    private static readonly GeoLocation Nearby = new(31.953, 35.875);   // ~0.6 km away
    private static readonly GeoLocation Zarqa = new(32.07, 36.09);      // ~24 km away

    private static DateTimeOffset At(int hour, int minute = 0) => new(2030, 1, 6, hour, minute, 0, TimeSpan.FromHours(3));

    private static TimeRange Range(int fromHour, int toHour) => new(At(fromHour), At(toHour));

    private static TimeRange Job(int hour, int minute = 0, int minutes = 45) => new(At(hour, minute), At(hour, minute).AddMinutes(minutes));

    private static EmployeeSchedule Employee(TimeRange[] windows, params BookedJob[] jobs) =>
        new(Guid.NewGuid(), windows, jobs);

    [Fact]
    public void Job_must_fit_inside_a_working_window()
    {
        var employee = Employee([Range(10, 14)]);

        Assert.True(SlotPlanner.CanTake(employee, Job(13, 0), Abdoun, Rules));
        Assert.False(SlotPlanner.CanTake(employee, Job(13, 30), Abdoun, Rules)); // ends 14:15
        Assert.False(SlotPlanner.CanTake(employee, Job(9, 30), Abdoun, Rules));
    }

    [Fact]
    public void Overlapping_job_is_rejected()
    {
        var employee = Employee([Range(10, 18)], new BookedJob(Job(12), Abdoun));

        Assert.False(SlotPlanner.CanTake(employee, Job(12, 30), Abdoun, Rules));
    }

    [Fact]
    public void Back_to_back_hourly_jobs_nearby_fit_with_default_rules()
    {
        // 45 min job ends 12:45; travel ~5 min (minimum) + 10 min buffer = 13:00.
        var employee = Employee([Range(10, 18)], new BookedJob(Job(12), Abdoun));

        Assert.True(SlotPlanner.CanTake(employee, Job(13), Nearby, Rules));
        Assert.True(SlotPlanner.CanTake(employee, Job(11), Nearby, Rules));
    }

    [Fact]
    public void Far_neighbouring_job_needs_more_travel_time()
    {
        // Zarqa ↔ Abdoun ≈ 24 km × 1.4 / 25 km/h ≈ 81 min > 45 min max travel.
        var employee = Employee([Range(10, 18)], new BookedJob(Job(12), Zarqa));

        Assert.False(SlotPlanner.CanTake(employee, Job(13), Abdoun, Rules));
        Assert.False(SlotPlanner.CanTake(employee, Job(15), Abdoun, Rules)); // plenty of time, but beyond max travel
    }

    [Fact]
    public void Job_in_another_shift_does_not_constrain_travel()
    {
        var employee = Employee([Range(8, 12), Range(14, 18)], new BookedJob(Job(11), Zarqa));

        Assert.True(SlotPlanner.CanTake(employee, Job(14), Abdoun, Rules));
    }

    [Fact]
    public void Least_loaded_eligible_employee_is_chosen()
    {
        var busy = Employee([Range(10, 18)], new BookedJob(Job(10), Abdoun), new BookedJob(Job(16), Abdoun));
        var light = Employee([Range(10, 18)], new BookedJob(Job(16), Abdoun));
        var offShift = Employee([Range(18, 22)]);

        var chosen = SlotPlanner.ChooseEmployee([busy, light, offShift], Job(13), Abdoun, Rules, Range(0, 23));

        Assert.Same(light, chosen);
    }

    [Fact]
    public void Ties_are_broken_by_employee_id()
    {
        var a = new EmployeeSchedule(Guid.Parse("00000000-0000-0000-0000-000000000002"), [Range(10, 18)], []);
        var b = new EmployeeSchedule(Guid.Parse("00000000-0000-0000-0000-000000000001"), [Range(10, 18)], []);

        Assert.Same(b, SlotPlanner.ChooseEmployee([a, b], Job(12), Abdoun, Rules, Range(0, 23)));
    }

    [Theory]
    [InlineData(45, 60, new[] { "10:00", "11:00", "12:00", "13:00", "14:00", "15:00", "16:00", "17:00", "18:00", "19:00" })]
    [InlineData(90, 60, new[] { "10:00", "11:00", "12:00", "13:00", "14:00", "15:00", "16:00", "17:00", "18:00" })]
    [InlineData(45, 120, new[] { "10:00", "12:00", "14:00", "16:00", "18:00" })]
    public void Fixed_start_times_finish_by_closing(int duration, int interval, string[] expected)
    {
        var hours = new DayHours(DayOfWeek.Monday, true, new TimeOnly(10, 0), new TimeOnly(20, 0));

        var starts = SlotPlanner.StartTimes(hours, interval, duration).Select(t => t.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(expected, starts);
    }

    [Fact]
    public void Closed_day_has_no_start_times() =>
        Assert.Empty(SlotPlanner.StartTimes(new DayHours(DayOfWeek.Friday, false, new TimeOnly(10, 0), new TimeOnly(20, 0)), 60, 45));

    [Fact]
    public void Travel_estimate_uses_distance_and_minimum()
    {
        Assert.InRange(TravelEstimator.DistanceKm(Abdoun, Zarqa), 22, 27);
        Assert.Equal(5, TravelEstimator.Minutes(Abdoun, Abdoun, Rules));
        Assert.InRange(TravelEstimator.Minutes(Abdoun, Zarqa, Rules), 75, 90);
    }

    [Fact]
    public void Default_settings_are_valid_and_bad_hours_are_not()
    {
        var defaults = SchedulingSettings.CreateDefault(DateTimeOffset.UnixEpoch);
        var values = new SchedulingSettingsValues(defaults.WeeklyHours, 60, 60, 14, defaults.Travel);
        Assert.True(SchedulingSettingsService.IsValid(values));

        var closingBeforeOpening = values.WeeklyHours.Select(h => h with { OpensAt = new TimeOnly(21, 0) }).ToList();
        Assert.False(SchedulingSettingsService.IsValid(values with { WeeklyHours = closingBeforeOpening }));
        Assert.False(SchedulingSettingsService.IsValid(values with { WeeklyHours = values.WeeklyHours.Take(6).ToList() }));
        Assert.False(SchedulingSettingsService.IsValid(values with { BookingHorizonDays = 0 }));
    }
}
