using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Najm.IntegrationTests.Infrastructure;
using Najm.Modules.Scheduling.Contracts;

namespace Najm.IntegrationTests.Scheduling;

/// <summary>
/// Every employee is a candidate on every date, and all tests share one database, so each test plans on its own
/// future date. Availability and reservations run on a second host whose clock is set to the day before.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class SchedulingTests(NajmApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Amman = TimeSpan.FromHours(3);
    private static int _dateCounter;

    private readonly DateOnly _date = new DateOnly(2031, 3, 2).AddDays(Interlocked.Increment(ref _dateCounter) * 2);
    private WebApplicationFactory<Program> _timed = null!;
    private FakeTimeProvider _clock = null!;
    private HttpClient _admin = null!;
    private HttpClient _guest = null!;

    public async Task InitializeAsync()
    {
        (_timed, _clock) = factory.WithClockAndSettings(new Dictionary<string, string>());
        _clock.SetUtcNow(Local(_date.AddDays(-1), 9).ToUniversalTime());
        _guest = _timed.CreateClient();
        _admin = await factory.AdminClientAsync();
    }

    public async Task DisposeAsync()
    {
        _admin.Dispose();
        _guest.Dispose();
        await _timed.DisposeAsync();
    }

    private static DateTimeOffset Local(DateOnly date, int hour, int minute = 0) =>
        new(date.ToDateTime(new TimeOnly(hour, minute)), Amman);

    private DateTimeOffset At(int hour, int minute = 0) => Local(_date, hour, minute);

    // ---- helpers ----

    private async Task<(Guid Id, string Mobile)> CreateEmployeeAsync()
    {
        var mobile = NajmApiFactory.NewMobile();
        var employee = await _admin.CreateAsync("/api/v1/admin/employees", new
        {
            mobile,
            employeeCode = "T-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            fullName = "Test Employee",
        });
        return (employee.Id(), mobile);
    }

    private async Task<Guid> AddShiftAsync(Guid employeeId, int fromHour, int toHour) =>
        (await _admin.CreateAsync($"/api/v1/admin/employees/{employeeId}/shifts", new { startsAt = At(fromHour), endsAt = At(toHour) })).Id();

    private async Task<Guid> EmployeeOnShiftAsync(int fromHour = 10, int toHour = 20)
    {
        var (id, _) = await CreateEmployeeAsync();
        await AddShiftAsync(id, fromHour, toHour);
        return id;
    }

    private async Task<(Guid VehicleCategoryId, Guid PackageId)> CreateServiceAsync(int durationMinutes = 45)
    {
        var category = await _admin.CreateLookupAsync("/api/v1/admin/catalog/categories", TestData.Unique("Exterior"));
        var sedan = await _admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Sedan"));
        var package = (await _admin.CreateAsync("/api/v1/admin/catalog/packages", new
        {
            categoryId = category,
            nameEn = "Express Wash",
            nameAr = "غسيل سريع",
            descriptionEn = "Exterior hand wash",
            descriptionAr = "غسيل خارجي يدوي",
            features = Array.Empty<object>(),
            prices = new[] { new { vehicleCategoryId = sedan, price = 7.5m, durationMinutes } },
        })).Id();
        return (sedan, package);
    }

    private sealed record Setup(Guid VehicleCategoryId, Guid PackageId, double Lat, double Lng);

    private async Task<Setup> CreateSetupAsync(int durationMinutes = 45)
    {
        var (_, lat, lng) = await _admin.CreateAreaAsync(TestData.Unique("Area"));
        var (vehicle, package) = await CreateServiceAsync(durationMinutes);
        return new Setup(vehicle, package, lat, lng);
    }

    private Task<HttpResponseMessage> AvailabilityAsync(Setup s, DateOnly? date = null, double? lat = null, Guid? vehicleCategoryId = null)
    {
        var d = (date ?? _date).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var la = (lat ?? s.Lat).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var ln = s.Lng.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return _guest.GetAsync($"/api/v1/availability?date={d}&latitude={la}&longitude={ln}&vehicleCategoryId={vehicleCategoryId ?? s.VehicleCategoryId}&packageId={s.PackageId}");
    }

    private async Task<int[]> SlotHoursAsync(Setup s)
    {
        var response = await AvailabilityAsync(s);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.StatusCode == HttpStatusCode.OK, body.ToString());
        return body.GetProperty("slots").EnumerateArray()
            .Select(slot => slot.GetProperty("startsAt").GetDateTimeOffset())
            .Select(start =>
            {
                Assert.Equal(Amman, start.Offset);
                return start.Hour;
            })
            .ToArray();
    }

    private async Task<Result> ReserveAsync(Setup s, int hour, int durationMinutes = 45, Guid? employeeId = null)
    {
        await using var scope = _timed.Services.CreateAsyncScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<IScheduler>();
        var result = await scheduler.ReserveAsync(
            new ReservationRequest(At(hour), durationMinutes, s.Lat, s.Lng, ReferenceId: null, EmployeeId: employeeId), CancellationToken.None);
        return new Result(result.IsSuccess ? result.Value : null, result.IsSuccess ? null : result.Error.Code);
    }

    private sealed record Result(Reservation? Reservation, string? ErrorCode);

    // ---- employees and shifts ----

    [Fact]
    public async Task Employee_signs_in_to_the_employee_app_and_sees_own_shifts()
    {
        var (id, mobile) = await CreateEmployeeAsync();
        await AddShiftAsync(id, 9, 17);

        using var app = factory.CreateClient();
        var auth = await app.SignInAsync(mobile, "Employee");
        app.WithBearer(auth.GetProperty("accessToken").GetString()!);

        var me = await app.GetFromJsonAsync<JsonElement>("/api/v1/employee/me");
        Assert.Equal(id, me.Id());

        var from = Uri.EscapeDataString(At(0).ToString("O"));
        var to = Uri.EscapeDataString(At(23).ToString("O"));
        var shifts = await app.GetFromJsonAsync<JsonElement[]>($"/api/v1/employee/shifts?from={from}&to={to}");
        var shift = Assert.Single(shifts!);
        Assert.Equal(At(9), shift.GetProperty("startsAt").GetDateTimeOffset());

        // Employees cannot reach admin endpoints.
        Assert.Equal(HttpStatusCode.Forbidden, (await app.GetAsync("/api/v1/admin/employees")).StatusCode);
    }

    [Fact]
    public async Task Employee_mobile_and_code_must_be_unique()
    {
        var (_, mobile) = await CreateEmployeeAsync();

        var sameMobile = await _admin.PostAsJsonAsync("/api/v1/admin/employees", new { mobile, employeeCode = "T-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(), fullName = "X" });
        Assert.Equal(HttpStatusCode.Conflict, sameMobile.StatusCode);
        Assert.Equal("identity.mobile_in_use", await sameMobile.ErrorCodeAsync());

        var code = "T-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        await _admin.CreateAsync("/api/v1/admin/employees", new { mobile = NajmApiFactory.NewMobile(), employeeCode = code, fullName = "A" });
        var sameCode = await _admin.PostAsJsonAsync("/api/v1/admin/employees", new { mobile = NajmApiFactory.NewMobile(), employeeCode = code.ToLowerInvariant(), fullName = "B" });
        Assert.Equal(HttpStatusCode.Conflict, sameCode.StatusCode);
        Assert.Equal("employees.code_duplicate", await sameCode.ErrorCodeAsync());
    }

    [Fact]
    public async Task Overlapping_and_invalid_shifts_are_rejected()
    {
        var employee = await EmployeeOnShiftAsync(10, 14);
        var url = $"/api/v1/admin/employees/{employee}/shifts";

        var overlap = await _admin.PostAsJsonAsync(url, new { startsAt = At(13), endsAt = At(18) });
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        Assert.Equal("employees.shift_overlap", await overlap.ErrorCodeAsync());

        var backwards = await _admin.PostAsJsonAsync(url, new { startsAt = At(18), endsAt = At(16) });
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);
        Assert.Equal("employees.shift_invalid", await backwards.ErrorCodeAsync());

        var tooLong = await _admin.PostAsJsonAsync(url, new { startsAt = At(14), endsAt = At(14).AddHours(17) });
        Assert.Equal("employees.shift_invalid", await tooLong.ErrorCodeAsync());

        // Adjacent shifts are fine.
        await _admin.CreateAsync(url, new { startsAt = At(14), endsAt = At(18) });
    }

    // ---- availability ----

    [Fact]
    public async Task Slots_follow_shift_hours_and_fixed_start_times()
    {
        var setup = await CreateSetupAsync();
        await EmployeeOnShiftAsync(12, 16);

        Assert.Equal(new[] { 12, 13, 14, 15 }, await SlotHoursAsync(setup));

        var body = await (await AvailabilityAsync(setup)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(45, body.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(7.5m, body.GetProperty("totalPrice").GetDecimal());
        Assert.Equal("Asia/Amman", body.GetProperty("timeZone").GetString());
    }

    [Fact]
    public async Task No_employees_on_shift_means_no_slots()
    {
        var setup = await CreateSetupAsync();

        Assert.Empty(await SlotHoursAsync(setup));
    }

    [Fact]
    public async Task Minimum_lead_time_hides_slots_that_start_too_soon()
    {
        var setup = await CreateSetupAsync();
        await EmployeeOnShiftAsync(10, 16);
        _clock.SetUtcNow(At(12, 30).ToUniversalTime());

        Assert.Equal(new[] { 14, 15 }, await SlotHoursAsync(setup));
    }

    [Fact]
    public async Task Dates_outside_the_booking_window_are_rejected()
    {
        var setup = await CreateSetupAsync();

        var tooFar = await AvailabilityAsync(setup, _date.AddDays(15));
        Assert.Equal(HttpStatusCode.BadRequest, tooFar.StatusCode);
        Assert.Equal("scheduling.date_out_of_range", await tooFar.ErrorCodeAsync());

        var past = await AvailabilityAsync(setup, _date.AddDays(-2));
        Assert.Equal("scheduling.date_out_of_range", await past.ErrorCodeAsync());
    }

    [Fact]
    public async Task Closed_days_have_no_slots()
    {
        var setup = await CreateSetupAsync();
        await EmployeeOnShiftAsync();
        var closure = await _admin.CreateAsync("/api/v1/admin/scheduling/closures", new { startDate = _date, endDate = _date, reason = "Holiday" });

        Assert.Empty(await SlotHoursAsync(setup));

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"/api/v1/admin/scheduling/closures/{closure.Id()}")).StatusCode);
        Assert.Equal(10, (await SlotHoursAsync(setup)).Length);
    }

    [Fact]
    public async Task Unavailability_removes_the_employee_for_that_period()
    {
        var setup = await CreateSetupAsync();
        var employee = await EmployeeOnShiftAsync();

        var unavailable = await _admin.CreateAsync(
            $"/api/v1/admin/employees/{employee}/unavailability", new { startsAt = At(12), endsAt = At(14), reason = "Doctor" });
        Assert.Equal(0, unavailable.GetProperty("affectedReservations").GetInt32());

        Assert.Equal(new[] { 10, 11, 14, 15, 16, 17, 18, 19 }, await SlotHoursAsync(setup));

        var id = unavailable.GetProperty("unavailability").Id();
        await _admin.DeleteAsync($"/api/v1/admin/employees/{employee}/unavailability/{id}");
        Assert.Equal(10, (await SlotHoursAsync(setup)).Length);
    }

    [Fact]
    public async Task Uncovered_location_and_unpriced_vehicle_are_rejected()
    {
        var setup = await CreateSetupAsync();

        var outside = await AvailabilityAsync(setup, lat: setup.Lat + 0.01);
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Equal("scheduling.location_not_covered", await outside.ErrorCodeAsync());

        var pickup = await _admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Pickup"));
        var unpriced = await AvailabilityAsync(setup, vehicleCategoryId: pickup);
        Assert.Equal("catalog.package_unavailable", await unpriced.ErrorCodeAsync());

        var missing = await _guest.GetAsync("/api/v1/availability?latitude=31.9&longitude=35.9");
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    // ---- reservations ----

    [Fact]
    public async Task Concurrent_reservations_never_double_book_an_employee()
    {
        var setup = await CreateSetupAsync();
        await EmployeeOnShiftAsync(10, 14);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ReserveAsync(setup, 11)));

        Assert.Single(results, r => r.Reservation is not null);
        Assert.All(results.Where(r => r.Reservation is null), r => Assert.Equal("scheduling.slot_unavailable", r.ErrorCode));
        Assert.Equal(new[] { 10, 12, 13 }, await SlotHoursAsync(setup));
    }

    [Fact]
    public async Task Concurrent_reservations_fill_each_employee_once()
    {
        var setup = await CreateSetupAsync();
        var first = await EmployeeOnShiftAsync(10, 14);
        var second = await EmployeeOnShiftAsync(10, 14);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ReserveAsync(setup, 11)));

        var assigned = results.Where(r => r.Reservation is not null).Select(r => r.Reservation!.EmployeeId).Order().ToArray();
        Assert.Equal(new[] { first, second }.Order().ToArray(), assigned);
    }

    [Fact]
    public async Task Work_is_spread_to_the_least_booked_employee()
    {
        var setup = await CreateSetupAsync();
        await EmployeeOnShiftAsync();
        await EmployeeOnShiftAsync();

        var morning = await ReserveAsync(setup, 10);
        var noon = await ReserveAsync(setup, 13);
        var afternoon = await ReserveAsync(setup, 16);

        Assert.NotEqual(morning.Reservation!.EmployeeId, noon.Reservation!.EmployeeId);
        Assert.NotNull(afternoon.Reservation);
    }

    [Fact]
    public async Task Buffer_and_travel_time_are_kept_between_jobs()
    {
        // 50-minute jobs: a job at 11:00 ends 11:50, leaving 10 min < 5 min travel + 10 min buffer before 12:00.
        var setup = await CreateSetupAsync(durationMinutes: 50);
        await EmployeeOnShiftAsync(10, 15);

        Assert.NotNull((await ReserveAsync(setup, 11, 50)).Reservation);

        Assert.Equal(new[] { 13, 14 }, await SlotHoursAsync(setup));
        Assert.Equal("scheduling.slot_unavailable", (await ReserveAsync(setup, 12, 50)).ErrorCode);
    }

    [Fact]
    public async Task Reservations_outside_the_booking_rules_are_rejected()
    {
        var setup = await CreateSetupAsync();
        await EmployeeOnShiftAsync();

        Assert.Equal("scheduling.slot_unavailable", (await ReserveAsync(setup, 21)).ErrorCode); // after closing

        await using var scope = _timed.Services.CreateAsyncScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<IScheduler>();
        var offGrid = await scheduler.ReserveAsync(new ReservationRequest(At(12, 30), 45, setup.Lat, setup.Lng), CancellationToken.None);
        Assert.Equal("scheduling.slot_unavailable", offGrid.Error?.Code);

        var tooFar = await scheduler.ReserveAsync(new ReservationRequest(At(12).AddDays(20), 45, setup.Lat, setup.Lng), CancellationToken.None);
        Assert.Equal("scheduling.date_out_of_range", tooFar.Error?.Code);

        // Admins may place a job off the fixed grid.
        var manual = await scheduler.ReserveAsync(
            new ReservationRequest(At(12, 30), 45, setup.Lat, setup.Lng, BypassBookingWindow: true), CancellationToken.None);
        Assert.True(manual.IsSuccess);
    }

    [Fact]
    public async Task Released_reservation_frees_the_slot()
    {
        var setup = await CreateSetupAsync();
        await EmployeeOnShiftAsync(10, 13);
        var reserved = (await ReserveAsync(setup, 11)).Reservation!;
        Assert.Equal(new[] { 10, 12 }, await SlotHoursAsync(setup));

        await using (var scope = _timed.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IScheduler>().ReleaseAsync(reserved.ReservationId, CancellationToken.None);
        }

        Assert.Equal(new[] { 10, 11, 12 }, await SlotHoursAsync(setup));
    }

    [Fact]
    public async Task Roster_changes_report_affected_reservations()
    {
        var setup = await CreateSetupAsync();
        var (employee, _) = await CreateEmployeeAsync();
        var shift = await AddShiftAsync(employee, 10, 20);
        Assert.NotNull((await ReserveAsync(setup, 11)).Reservation);

        var unavailable = await _admin.CreateAsync(
            $"/api/v1/admin/employees/{employee}/unavailability", new { startsAt = At(10, 30), endsAt = At(12), reason = "Car service" });
        Assert.Equal(1, unavailable.GetProperty("affectedReservations").GetInt32());

        var moved = await _admin.PutAsJsonAsync($"/api/v1/admin/employees/{employee}/shifts/{shift}", new { startsAt = At(13), endsAt = At(20) });
        Assert.Equal(1, (await moved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("affectedReservations").GetInt32());

        var deactivated = await _admin.PutAsJsonAsync($"/api/v1/admin/employees/{employee}", new { employeeCode = "T-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(), fullName = "Gone", isActive = false });
        var body = await deactivated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("affectedReservations").GetInt32());
        Assert.False(body.GetProperty("employee").GetProperty("isActive").GetBoolean());
        Assert.Empty(await SlotHoursAsync(setup));
    }

    // ---- settings ----

    [Fact]
    public async Task Settings_can_be_read_and_invalid_updates_are_rejected()
    {
        var settings = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/scheduling/settings");
        Assert.Equal(7, settings.GetProperty("weeklyHours").GetArrayLength());
        Assert.Equal(60, settings.GetProperty("slotIntervalMinutes").GetInt32());

        var badTime = JsonSerializer.Deserialize<Dictionary<string, object>>(settings.GetRawText())!;
        badTime["weeklyHours"] = settings.GetProperty("weeklyHours").EnumerateArray()
            .Select(h => new { day = h.GetProperty("day").GetString(), isOpen = true, opensAt = "25:00", closesAt = "20:00" })
            .ToArray();
        var response = await _admin.PutAsJsonAsync("/api/v1/admin/scheduling/settings", badTime);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("scheduling.settings_invalid", await response.ErrorCodeAsync());

        var badInterval = JsonSerializer.Deserialize<Dictionary<string, object>>(settings.GetRawText())!;
        badInterval["slotIntervalMinutes"] = 0;
        response = await _admin.PutAsJsonAsync("/api/v1/admin/scheduling/settings", badInterval);
        Assert.Equal("scheduling.settings_invalid", await response.ErrorCodeAsync());

        // Writing the current values back is accepted and changes nothing.
        response = await _admin.PutAsJsonAsync("/api/v1/admin/scheduling/settings", settings);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Admin_endpoints_require_the_admin_role()
    {
        using var customer = await factory.CustomerClientAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/v1/admin/employees")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/v1/admin/scheduling/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/v1/employee/me")).StatusCode);
    }
}
