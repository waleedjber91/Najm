using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Administration;

/// <summary>
/// Phase 7: attendance, the audit log, branding, customer deactivation, reports and CSV exports, and an end-to-end
/// MVP run (book → visit → cash → rating → reports). Each test uses its own business day in 2035.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class AdminOperationsTests(NajmApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Amman = TimeSpan.FromHours(3);
    private static int _dateCounter;

    private readonly DateOnly _date = new DateOnly(2035, 2, 1).AddDays(Interlocked.Increment(ref _dateCounter) * 2);
    private WebApplicationFactory<Program> _timed = null!;
    private FakeTimeProvider _clock = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        (_timed, _clock) = factory.WithClockAndSettings(new Dictionary<string, string>());
        SetTime(_date.AddDays(-2), 9);
        using var realAdmin = await factory.AdminClientAsync();
        _admin = _timed.CreateClient();
        _admin.DefaultRequestHeaders.Authorization = realAdmin.DefaultRequestHeaders.Authorization;
    }

    public async Task DisposeAsync()
    {
        _admin.Dispose();
        await _timed.DisposeAsync();
    }

    private static DateTimeOffset Local(DateOnly date, int hour, int minute = 0) =>
        new(date.ToDateTime(new TimeOnly(hour, minute)), Amman);

    private DateTimeOffset At(int hour, int minute = 0) => Local(_date, hour, minute);

    private void SetTime(DateOnly date, int hour, int minute = 0) => _clock.SetUtcNow(Local(date, hour, minute).ToUniversalTime());

    private void SetTime(int hour, int minute = 0) => SetTime(_date, hour, minute);

    private string Day => _date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task<JsonElement> OkJsonAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonElement.Parse(text);
    }

    private static async Task<string> CsvAsync(HttpResponseMessage response)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {System.Text.Encoding.UTF8.GetString(bytes)}");
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]); // BOM, so Excel reads Arabic correctly
        return System.Text.Encoding.UTF8.GetString(bytes[3..]);
    }

    // ---------- setup ----------

    private sealed record World(Guid VehicleCategoryId, Guid MakeId, Guid ModelId, Guid ColorId, Guid PackageId, double Lat, double Lng);

    private sealed record Customer(HttpClient Client, Guid Id, string Mobile, string RefreshToken, Guid AddressId, Guid VehicleId);

    private sealed record Washer(Guid Id, Guid ShiftId, string Name, HttpClient Client);

    private async Task<World> CreateWorldAsync()
    {
        var refs = await _admin.CreateVehicleRefsAsync();
        var category = await _admin.CreateLookupAsync("/api/v1/admin/catalog/categories", TestData.Unique("Exterior"));
        var package = (await _admin.CreateAsync("/api/v1/admin/catalog/packages", new
        {
            categoryId = category,
            nameEn = "Express Wash",
            nameAr = "غسيل سريع",
            descriptionEn = (string?)null,
            descriptionAr = (string?)null,
            imageUrl = (string?)null,
            features = Array.Empty<object>(),
            prices = new[] { new { vehicleCategoryId = refs.CategoryId, price = 7.5m, durationMinutes = 40 } },
        })).Id();
        var (_, lat, lng) = await _admin.CreateAreaAsync(TestData.Unique("Area"));
        return new World(refs.CategoryId, refs.MakeId, refs.ModelId, refs.ColorId, package, lat, lng);
    }

    private async Task<Customer> CreateCustomerAsync(World? world)
    {
        var client = _timed.CreateClient();
        var mobile = NajmApiFactory.NewMobile();
        var auth = await client.SignInAsync(mobile);
        client.WithBearer(auth.GetProperty("accessToken").GetString()!);
        await client.PatchAsJsonAsync("/api/v1/me", new { fullName = "Rana Customer" });
        Guid address = default, vehicle = default;
        if (world is not null)
        {
            address = (await client.CreateAsync("/api/v1/me/addresses", new
            {
                label = "Home", latitude = world.Lat, longitude = world.Lng, street = "Test street", buildingNumber = "12",
            })).Id();
            vehicle = (await client.CreateAsync("/api/v1/me/vehicles", new
            {
                vehicleCategoryId = world.VehicleCategoryId,
                makeId = world.MakeId,
                modelId = world.ModelId,
                colorId = world.ColorId,
                year = 2020,
                plateNumber = $"40-{Random.Shared.Next(10000, 99999)}",
            })).Id();
        }

        return new Customer(
            client, auth.GetProperty("user").GetProperty("id").GetGuid(), mobile, auth.GetProperty("refreshToken").GetString()!, address, vehicle);
    }

    private async Task<Washer> WasherOnShiftAsync(int fromHour = 10, int toHour = 18)
    {
        var mobile = NajmApiFactory.NewMobile();
        var name = TestData.Unique("Washer");
        var id = (await _admin.CreateAsync("/api/v1/admin/employees", new
        {
            mobile,
            employeeCode = "W-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            fullName = name,
        })).Id();
        var shift = (await _admin.CreateAsync($"/api/v1/admin/employees/{id}/shifts", new { startsAt = At(fromHour), endsAt = At(toHour) })).Id();
        var client = _timed.CreateClient();
        var auth = await client.SignInAsync(mobile, "Employee");
        client.WithBearer(auth.GetProperty("accessToken").GetString()!);
        return new Washer(id, shift, name, client);
    }

    private Task<HttpResponseMessage> PutAttendance(Washer washer, object body) =>
        _admin.PutAsJsonAsync($"/api/v1/admin/employees/{washer.Id}/attendance/{washer.ShiftId}", body);

    private async Task<JsonElement[]> AuditAsync(string query) =>
        (await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/audit-events?{query}"))).GetProperty("items").EnumerateArray().ToArray();

    private static Task<HttpResponseMessage> Step(Washer washer, Guid booking, string step, object? body = null) =>
        washer.Client.PostAsJsonAsync($"/api/v1/employee/bookings/{booking}/{step}", body ?? new { });

    private static Task<HttpResponseMessage> PayAsync(Washer washer, Guid booking, decimal amount)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/employee/bookings/{booking}/cash-payment")
        {
            Content = JsonContent.Create(new { amount }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return washer.Client.SendAsync(request);
    }

    private async Task<JsonElement> BookAsync(Customer customer, World world, int hour)
    {
        var body = await OkJsonAsync(
            await customer.Client.PostAsJsonAsync("/api/v1/bookings", new
            {
                location = new { addressId = customer.AddressId },
                items = new[] { new { vehicleId = customer.VehicleId, packageId = world.PackageId, extraIds = Array.Empty<Guid>(), startsAt = At(hour) } },
            }),
            HttpStatusCode.Created);
        return body.GetProperty("bookings")[0];
    }

    private Task<HttpResponseMessage> ServiceSettingsAsync(int photos) => _admin.PutAsJsonAsync("/api/v1/admin/service-settings", new
    {
        arrivalRadiusMeters = 100, maxGpsAccuracyMeters = 50, minBeforePhotos = photos, minAfterPhotos = photos,
        maxPhotosPerKind = 10, maxPhotoSizeMb = 10, onTheWayLeadMinutes = 180, contactVisibleBeforeMinutes = 120,
    });

    // ---------- attendance ----------

    [Fact]
    public async Task Attendance_is_recorded_per_shift_adjusted_with_a_reason_and_audited()
    {
        var washer = await WasherOnShiftAsync(10, 18);
        var other = await WasherOnShiftAsync(12, 16);

        // Before the shift: only an excused absence.
        Assert.Equal("employees.attendance_not_started", await (await PutAttendance(washer, new { status = "Present" })).ErrorCodeAsync());
        var excused = await OkJsonAsync(await PutAttendance(other, new { status = "Excused", notes = "Sick leave" }));
        Assert.Equal("Excused", excused.GetProperty("status").GetString());

        SetTime(19);
        Assert.Equal("employees.attendance_invalid", await (await PutAttendance(washer, new { status = "Absent", actualStart = At(10) })).ErrorCodeAsync());
        Assert.Equal("employees.attendance_invalid", await (await PutAttendance(washer, new { status = "Late", actualStart = At(12), actualEnd = At(11) })).ErrorCodeAsync());

        var late = await OkJsonAsync(await PutAttendance(washer, new { status = "Late", actualStart = At(10, 25), actualEnd = At(18) }));
        Assert.Equal(25, late.GetProperty("lateMinutes").GetInt32());
        Assert.Equal(At(10, 25), late.GetProperty("actualStart").GetDateTimeOffset());
        Assert.Equal(0, late.GetProperty("adjustments").GetInt32());

        // Changing it needs a reason.
        Assert.Equal("employees.adjustment_reason_required", await (await PutAttendance(washer, new { status = "Present", actualStart = At(10) })).ErrorCodeAsync());
        var adjusted = await OkJsonAsync(await PutAttendance(washer, new { status = "Present", actualStart = At(10), reason = "Traffic accident on the way, approved" }));
        Assert.Equal("Present", adjusted.GetProperty("status").GetString());
        Assert.Equal(1, adjusted.GetProperty("adjustments").GetInt32());
        Assert.False(adjusted.TryGetProperty("lateMinutes", out var minutes) && minutes.ValueKind != JsonValueKind.Null);

        // Daily sheet: both shifts with counts.
        var sheet = await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/attendance?date={Day}"));
        var mine = sheet.GetProperty("shifts").EnumerateArray().Where(s => s.GetProperty("employeeId").GetGuid() == washer.Id || s.GetProperty("employeeId").GetGuid() == other.Id).ToList();
        Assert.Equal(2, mine.Count);
        Assert.True(sheet.GetProperty("counts").GetProperty("excused").GetInt32() >= 1);

        // History and export.
        var history = await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/employees/{washer.Id}/attendance?from={Day}&to={Day}"));
        Assert.Equal(1, history.GetProperty("counts").GetProperty("present").GetInt32());
        Assert.Equal("common.date_range_invalid", await (await _admin.GetAsync($"/api/v1/admin/employees/{washer.Id}/attendance?from={Day}&to={_date.AddDays(-1):yyyy-MM-dd}")).ErrorCodeAsync());
        var csv = await CsvAsync(await _admin.GetAsync($"/api/v1/admin/attendance/export?from={Day}&to={Day}"));
        Assert.StartsWith("Date,Employee code,Employee,", csv, StringComparison.Ordinal);
        Assert.Contains($"{washer.Name},{Day} 10:00,{Day} 18:00,Present,{Day} 10:00,", csv, StringComparison.Ordinal);
        Assert.Contains("Traffic accident on the way", csv, StringComparison.Ordinal);

        // Audit: the adjustment, with who and why.
        var events = await AuditAsync($"entityType=Attendance&entityId={washer.ShiftId}");
        Assert.Equal(2, events.Length); // the recording and the adjustment; rejected attempts are not logged
        var last = events[0];
        Assert.Equal("Attendance.Record", last.GetProperty("action").GetString());
        Assert.Equal("PUT", last.GetProperty("method").GetString());
        Assert.Equal(NajmApiFactory.BootstrapAdminMobile, last.GetProperty("actorMobile").GetString());
        Assert.Equal("Traffic accident on the way, approved", last.GetProperty("reason").GetString());
        Assert.Contains("\"status\":\"Present\"", last.GetProperty("details").GetString(), StringComparison.Ordinal);
    }

    // ---------- audit ----------

    [Fact]
    public async Task Audit_log_keeps_successful_admin_writes_only_and_can_be_searched()
    {
        var name = TestData.Unique("Audited");
        var area = await _admin.CreateLookupAsync("/api/v1/admin/catalog/categories", name);
        var failed = await _admin.PostAsJsonAsync("/api/v1/admin/catalog/categories", new { nameEn = "", nameAr = "" });
        Assert.Equal(HttpStatusCode.BadRequest, failed.StatusCode);
        await _admin.GetAsync("/api/v1/admin/catalog/categories");

        var created = Assert.Single(await AuditAsync($"entityId={area}"));
        Assert.Equal("POST", created.GetProperty("method").GetString());
        Assert.Equal(201, created.GetProperty("statusCode").GetInt32());
        Assert.Contains(name, created.GetProperty("details").GetString(), StringComparison.Ordinal);

        var found = await AuditAsync($"search={Uri.EscapeDataString(area.ToString())}");
        Assert.Contains(found, e => e.GetProperty("id").GetGuid() == created.GetProperty("id").GetGuid());
        Assert.Contains(
            (await OkJsonAsync(await _admin.GetAsync("/api/v1/admin/audit-events/entity-types"))).EnumerateArray().Select(t => t.GetString()),
            t => t == created.GetProperty("entityType").GetString());

        // Customers and employees cannot read it.
        var customer = await CreateCustomerAsync(null);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.Client.GetAsync("/api/v1/admin/audit-events")).StatusCode);
    }

    // ---------- branding ----------

    [Fact]
    public async Task Branding_is_public_and_only_admins_change_it()
    {
        var anonymous = _timed.CreateClient();
        var before = await OkJsonAsync(await anonymous.GetAsync("/api/v1/branding"));
        Assert.Matches("^#[0-9A-F]{6}$", before.GetProperty("primaryColor").GetString()!);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync("/api/v1/admin/branding", new { })).StatusCode);
        Assert.Equal("administration.branding_invalid", await (await _admin.PutAsJsonAsync("/api/v1/admin/branding", new
        {
            appName = new { en = "Shine", ar = "لمعة" }, primaryColor = "blue", defaultLanguage = "ar",
        })).ErrorCodeAsync());
        Assert.Equal("administration.branding_invalid", await (await _admin.PutAsJsonAsync("/api/v1/admin/branding", new
        {
            appName = new { en = "Shine", ar = "لمعة" }, primaryColor = "#112233", logoUrl = "http://insecure.example/logo.png", defaultLanguage = "ar",
        })).ErrorCodeAsync());

        try
        {
            var saved = await OkJsonAsync(await _admin.PutAsJsonAsync("/api/v1/admin/branding", new
            {
                appName = new { en = " Shine ", ar = "لمعة" }, primaryColor = "#12ab34", logoUrl = "https://cdn.example.com/logo.png", defaultLanguage = "EN",
            }));
            Assert.Equal("Shine", saved.GetProperty("appName").GetProperty("en").GetString());
            var after = await OkJsonAsync(await anonymous.GetAsync("/api/v1/branding"));
            Assert.Equal("#12AB34", after.GetProperty("primaryColor").GetString());
            Assert.Equal("لمعة", after.GetProperty("appName").GetProperty("ar").GetString());
            Assert.Equal("en", after.GetProperty("defaultLanguage").GetString());
            Assert.Equal("https://cdn.example.com/logo.png", after.GetProperty("logoUrl").GetString());
        }
        finally
        {
            await OkJsonAsync(await _admin.PutAsJsonAsync("/api/v1/admin/branding", new
            {
                appName = before.GetProperty("appName"),
                primaryColor = before.GetProperty("primaryColor").GetString(),
                logoUrl = before.GetProperty("logoUrl").GetString(),
                defaultLanguage = before.GetProperty("defaultLanguage").GetString(),
            }));
        }
    }

    // ---------- customers ----------

    [Fact]
    public async Task Deactivated_customers_cannot_sign_in_until_activated_again()
    {
        var customer = await CreateCustomerAsync(null);
        Assert.Equal("customers.reason_required", await (await _admin.PostAsJsonAsync($"/api/v1/admin/customers/{customer.Id}/deactivate", new { reason = " " })).ErrorCodeAsync());
        Assert.Equal("customers.not_found", await (await _admin.PostAsJsonAsync($"/api/v1/admin/customers/{Guid.NewGuid()}/deactivate", new { reason = "x" })).ErrorCodeAsync());

        await OkJsonAsync(await _admin.PostAsJsonAsync($"/api/v1/admin/customers/{customer.Id}/deactivate", new { reason = "Repeated no-shows" }), HttpStatusCode.NoContent);
        Assert.False((await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/customers/{customer.Id}"))).GetProperty("isActive").GetBoolean());

        var anonymous = _timed.CreateClient();
        Assert.Equal("identity.session_invalid", await (await anonymous.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = customer.RefreshToken })).ErrorCodeAsync());
        await anonymous.RequestOtpAsync(customer.Mobile);
        // No code is sent to a blocked number (the reply looks the same, so numbers cannot be probed).
        Assert.Equal("identity.otp_invalid", await (await anonymous.VerifyOtpAsync(customer.Mobile, NajmApiFactory.FakeCode)).ErrorCodeAsync());

        var audit = Assert.Single(await AuditAsync($"entityType=Customers&entityId={customer.Id}"));
        Assert.Equal("Customers.Deactivate", audit.GetProperty("action").GetString());
        Assert.Equal("Repeated no-shows", audit.GetProperty("reason").GetString());

        await OkJsonAsync(await _admin.PostAsJsonAsync($"/api/v1/admin/customers/{customer.Id}/activate", new { }), HttpStatusCode.NoContent);
        await anonymous.SignInAsync(customer.Mobile);
    }

    // ---------- MVP acceptance ----------

    [Fact]
    public async Task Mvp_end_to_end_booking_visit_cash_rating_attendance_and_reports()
    {
        Assert.Equal(HttpStatusCode.OK, (await ServiceSettingsAsync(0)).StatusCode);
        try
        {
            var world = await CreateWorldAsync();
            var washer = await WasherOnShiftAsync(10, 14);
            var rana = await CreateCustomerAsync(world);
            var omar = await CreateCustomerAsync(world);

            // Customers book; one cancels.
            var done = await BookAsync(rana, world, 11);
            var cancelled = await BookAsync(omar, world, 12);
            await OkJsonAsync(await omar.Client.PostAsJsonAsync($"/api/v1/me/bookings/{cancelled.Id()}/cancel", new { reason = "Travelling" }));

            // The visit: on the way → arrived → started → completed → cash → rating.
            SetTime(10, 30);
            var booking = done.Id();
            await OkJsonAsync(await Step(washer, booking, "on-the-way"));
            await OkJsonAsync(await Step(washer, booking, "arrive", new { latitude = world.Lat, longitude = world.Lng, accuracyMeters = 5 }));
            await OkJsonAsync(await Step(washer, booking, "start"));
            await OkJsonAsync(await Step(washer, booking, "complete"));
            var paid = await OkJsonAsync(await PayAsync(washer, booking, 7.5m), HttpStatusCode.Created);
            var receipt = paid.GetProperty("receipt").GetProperty("receiptNumber").GetString()!;
            await OkJsonAsync(await rana.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/rating", new { score = 5 }), HttpStatusCode.Created);

            // End of the day: attendance.
            SetTime(15);
            await OkJsonAsync(await PutAttendance(washer, new { status = "Present", actualStart = At(10), actualEnd = At(14) }));

            // Reports.
            var report = await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/reports/operations?from={Day}&to={Day}"));
            var totals = report.GetProperty("totals");
            Assert.Equal(2, totals.GetProperty("bookings").GetInt32());
            Assert.Equal(1, totals.GetProperty("completed").GetInt32());
            Assert.Equal(1, totals.GetProperty("cancelled").GetInt32());
            Assert.Equal(7.5m, totals.GetProperty("revenue").GetDecimal());
            Assert.Equal(7.5m, totals.GetProperty("collected").GetDecimal());
            Assert.Equal(50.0, totals.GetProperty("completionRate").GetDouble());
            Assert.Equal(5.0, totals.GetProperty("averageRating").GetDouble());
            Assert.Equal(Day, Assert.Single(report.GetProperty("byDay").EnumerateArray()).GetProperty("key").GetString());
            var byEmployee = Assert.Single(report.GetProperty("byEmployee").EnumerateArray());
            Assert.Equal(washer.Id.ToString(), byEmployee.GetProperty("key").GetString());
            Assert.StartsWith(washer.Name, byEmployee.GetProperty("name").GetString(), StringComparison.Ordinal);
            Assert.Equal("Express Wash", Assert.Single(report.GetProperty("byPackage").EnumerateArray()).GetProperty("name").GetString());

            var operationsCsv = await CsvAsync(await _admin.GetAsync($"/api/v1/admin/reports/operations/export?from={Day}&to={Day}"));
            Assert.Contains("Total,Total,2,1,1,0,0,50,7.500,0.000,7.500,7.500,1,5", operationsCsv, StringComparison.Ordinal);

            var bookingsCsv = await CsvAsync(await _admin.GetAsync($"/api/v1/admin/bookings/export?from={Day}&to={Day}"));
            var lines = bookingsCsv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(3, lines.Length);
            Assert.StartsWith("Reference,Date,Start,End,Status,", lines[0], StringComparison.Ordinal);
            Assert.Contains(lines, l => l.StartsWith(done.GetProperty("reference").GetString() + $",{Day},11:00,11:40,Completed,Paid,Rana Customer,", StringComparison.Ordinal));
            Assert.Contains(lines, l => l.StartsWith(cancelled.GetProperty("reference").GetString(), StringComparison.Ordinal) && l.EndsWith(",Travelling", StringComparison.Ordinal));
            Assert.Equal("common.date_range_invalid", await (await _admin.GetAsync($"/api/v1/admin/bookings/export?from={Day}&to={_date.AddDays(100):yyyy-MM-dd}")).ErrorCodeAsync());

            var cashCsv = await CsvAsync(await _admin.GetAsync($"/api/v1/admin/payments/cash/export?from={Day}&to={Day}"));
            Assert.Contains($"{receipt},{done.GetProperty("reference").GetString()},{Day} 10:30,7.500,JOD,Confirmed,", cashCsv, StringComparison.Ordinal);

            var attendance = await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/attendance?date={Day}"));
            Assert.Contains(attendance.GetProperty("shifts").EnumerateArray(), s => s.GetProperty("shiftId").GetGuid() == washer.ShiftId && s.GetProperty("status").GetString() == "Present");
        }
        finally
        {
            Assert.Equal(HttpStatusCode.OK, (await ServiceSettingsAsync(2)).StatusCode);
        }
    }
}
