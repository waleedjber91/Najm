using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Execution;

/// <summary>
/// The employee's visit (on the way → arrived → photos → started → completed), cash collection and receipts, on a
/// host with a controllable clock. Each test plans on its own future date.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class ServiceExecutionTests(NajmApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Amman = TimeSpan.FromHours(3);
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0xFF, 0xD9];
    private static int _dateCounter;

    private readonly DateOnly _date = new DateOnly(2033, 3, 2).AddDays(Interlocked.Increment(ref _dateCounter) * 2);
    private WebApplicationFactory<Program> _timed = null!;
    private FakeTimeProvider _clock = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        (_timed, _clock) = factory.WithClockAndSettings(new Dictionary<string, string>());
        _clock.SetUtcNow(Local(_date.AddDays(-1), 9).ToUniversalTime());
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

    private void SetTime(int hour, int minute = 0) => _clock.SetUtcNow(At(hour, minute).ToUniversalTime());

    private string Day => _date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // ---------- setup ----------

    private sealed record World(Guid VehicleCategoryId, Guid MakeId, Guid ModelId, Guid ColorId, Guid PackageId, double Lat, double Lng);

    private sealed record Customer(HttpClient Client, Guid Id, Guid AddressId, Guid VehicleId);

    private sealed record Washer(Guid Id, HttpClient Client);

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

    private async Task<Customer> CreateCustomerAsync(World world)
    {
        var client = _timed.CreateClient();
        var auth = await client.SignInAsync(NajmApiFactory.NewMobile());
        client.WithBearer(auth.GetProperty("accessToken").GetString()!);
        await client.PatchAsJsonAsync("/api/v1/me", new { fullName = "Rana Customer" });
        var address = (await client.CreateAsync("/api/v1/me/addresses", new
        {
            label = "Home", latitude = world.Lat, longitude = world.Lng, street = "Test street", buildingNumber = "12",
        })).Id();
        var vehicle = (await client.CreateAsync("/api/v1/me/vehicles", new
        {
            vehicleCategoryId = world.VehicleCategoryId,
            makeId = world.MakeId,
            modelId = world.ModelId,
            colorId = world.ColorId,
            year = 2020,
            plateNumber = $"20-{Random.Shared.Next(10000, 99999)}",
        })).Id();
        return new Customer(client, auth.GetProperty("user").GetProperty("id").GetGuid(), address, vehicle);
    }

    private async Task<Washer> WasherOnShiftAsync(int fromHour = 10, int toHour = 18)
    {
        var mobile = NajmApiFactory.NewMobile();
        var id = (await _admin.CreateAsync("/api/v1/admin/employees", new
        {
            mobile,
            employeeCode = "W-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            fullName = "Field Washer",
        })).Id();
        await _admin.CreateAsync($"/api/v1/admin/employees/{id}/shifts", new { startsAt = At(fromHour), endsAt = At(toHour) });
        var client = _timed.CreateClient();
        var auth = await client.SignInAsync(mobile, "Employee");
        client.WithBearer(auth.GetProperty("accessToken").GetString()!);
        return new Washer(id, client);
    }

    private async Task<Guid> BookAsync(Customer customer, World world, int hour)
    {
        var response = await customer.Client.PostAsJsonAsync("/api/v1/bookings", new
        {
            location = new { addressId = customer.AddressId },
            items = new[] { new { vehicleId = customer.VehicleId, packageId = world.PackageId, extraIds = Array.Empty<Guid>(), startsAt = At(hour) } },
        });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.StatusCode == HttpStatusCode.Created, body.ToString());
        return body.GetProperty("bookings")[0].Id();
    }

    private static Task<HttpResponseMessage> Step(Washer washer, Guid booking, string step, object? body = null) =>
        washer.Client.PostAsJsonAsync($"/api/v1/employee/bookings/{booking}/{step}", body ?? new { });

    private static Task<HttpResponseMessage> Arrive(Washer washer, Guid booking, double lat, double lng, double? accuracy = 8) =>
        Step(washer, booking, "arrive", new { latitude = lat, longitude = lng, accuracyMeters = accuracy });

    private static Task<HttpResponseMessage> UploadAsync(Washer washer, Guid booking, string kind, byte[]? bytes = null, double? lat = null, double? lng = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes ?? Jpeg);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "photo.jpg");
        form.Add(new StringContent(kind), "kind");
        if (lat is { } la && lng is { } ln)
        {
            form.Add(new StringContent(la.ToString(CultureInfo.InvariantCulture)), "latitude");
            form.Add(new StringContent(ln.ToString(CultureInfo.InvariantCulture)), "longitude");
            form.Add(new StringContent("6"), "accuracyMeters");
        }

        return washer.Client.PostAsync($"/api/v1/employee/bookings/{booking}/photos", form);
    }

    private static Task<HttpResponseMessage> PayAsync(Washer washer, Guid booking, decimal amount, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/employee/bookings/{booking}/cash-payment")
        {
            Content = JsonContent.Create(new { amount }),
        };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return washer.Client.SendAsync(request);
    }

    private static async Task<JsonElement> OkJsonAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode}: {text}");
        return JsonElement.Parse(text);
    }

    private static string Status(JsonElement job) => job.GetProperty("job").GetProperty("status").GetString()!;

    // ---------- tests ----------

    [Fact]
    public async Task Full_visit_with_gps_photos_cash_and_receipt()
    {
        var world = await CreateWorldAsync();
        var washer = await WasherOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);
        var booking = await BookAsync(customer, world, 11);

        // Today's list; the customer's contact is hidden until 2 hours before.
        SetTime(7);
        var list = await washer.Client.GetFromJsonAsync<JsonElement[]>($"/api/v1/employee/bookings?date={Day}");
        Assert.Equal(booking, Assert.Single(list!).Id());
        var job = await washer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/employee/bookings/{booking}");
        Assert.Equal(JsonValueKind.Null, job.GetProperty("customer").ValueKind);
        Assert.Equal("bookings.too_early", await (await Step(washer, booking, "on-the-way")).ErrorCodeAsync());

        SetTime(10, 30);
        job = await OkJsonAsync(await Step(washer, booking, "on-the-way"));
        Assert.Equal("OnTheWay", Status(job));
        Assert.Equal("Rana Customer", job.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal("bookings.not_changeable", await (await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/cancel", new { })).ErrorCodeAsync());
        Assert.Equal("bookings.photo_stage_closed", await (await UploadAsync(washer, booking, "Before")).ErrorCodeAsync());
        Assert.Equal("payments.not_collectable", await (await PayAsync(washer, booking, 7.5m)).ErrorCodeAsync());

        // Arrival is GPS-checked.
        Assert.Equal("bookings.gps_required", await (await Arrive(washer, booking, world.Lat, world.Lng, accuracy: null)).ErrorCodeAsync());
        Assert.Equal("bookings.gps_inaccurate", await (await Arrive(washer, booking, world.Lat, world.Lng, accuracy: 80)).ErrorCodeAsync());
        Assert.Equal("bookings.too_far", await (await Arrive(washer, booking, world.Lat + 0.01, world.Lng)).ErrorCodeAsync());
        job = await OkJsonAsync(await Arrive(washer, booking, world.Lat + 0.0003, world.Lng));
        Assert.Equal("Arrived", Status(job));
        var distance = job.GetProperty("arrival").GetProperty("distanceMeters").GetDouble();
        Assert.InRange(distance, 25, 40);

        // Before photos are required to start; files are type-checked and served only through signed links.
        Assert.Equal("bookings.photos_missing", await (await Step(washer, booking, "start")).ErrorCodeAsync());
        Assert.Equal("bookings.photo_invalid", await (await UploadAsync(washer, booking, "Before", "not an image"u8.ToArray())).ErrorCodeAsync());
        var photo = await OkJsonAsync(await UploadAsync(washer, booking, "Before", lat: world.Lat, lng: world.Lng), HttpStatusCode.Created);
        await OkJsonAsync(await UploadAsync(washer, booking, "Before"), HttpStatusCode.Created);
        Assert.Equal("bookings.photo_stage_closed", await (await UploadAsync(washer, booking, "After")).ErrorCodeAsync());
        var url = photo.GetProperty("url").GetString()!;
        using (var anonymous = _timed.CreateClient())
        {
            var file = await anonymous.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Equal("image/jpeg", file.Content.Headers.ContentType?.MediaType);
            Assert.Equal(Jpeg, await file.Content.ReadAsByteArrayAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(url.Replace("sig=", "sig=x", StringComparison.Ordinal))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(url.Split('?')[0])).StatusCode);
        }

        job = await OkJsonAsync(await Step(washer, booking, "start"));
        Assert.Equal("ServiceStarted", Status(job));
        Assert.Equal("bookings.photo_stage_closed", (await (await washer.Client.DeleteAsync($"/api/v1/employee/bookings/{booking}/photos/{photo.Id()}")).ErrorCodeAsync()));

        // Cash: full amount only, idempotent, once.
        Assert.Equal("payments.amount_mismatch", await (await PayAsync(washer, booking, 5m)).ErrorCodeAsync());
        var key = Guid.NewGuid().ToString();
        var paid = await OkJsonAsync(await PayAsync(washer, booking, 7.5m, key), HttpStatusCode.Created);
        var replay = await OkJsonAsync(await PayAsync(washer, booking, 7.5m, key));
        Assert.Equal(paid.GetProperty("payment").Id(), replay.GetProperty("payment").Id());
        Assert.Equal("payments.already_paid", await (await PayAsync(washer, booking, 7.5m)).ErrorCodeAsync());

        // After photos are required to complete (the wrong one can be deleted while the stage is open).
        Assert.Equal("bookings.photos_missing", await (await Step(washer, booking, "complete")).ErrorCodeAsync());
        var mistake = await OkJsonAsync(await UploadAsync(washer, booking, "After"), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.NoContent, (await washer.Client.DeleteAsync($"/api/v1/employee/bookings/{booking}/photos/{mistake.Id()}")).StatusCode);
        await OkJsonAsync(await UploadAsync(washer, booking, "After"), HttpStatusCode.Created);
        await OkJsonAsync(await UploadAsync(washer, booking, "After"), HttpStatusCode.Created);
        job = await OkJsonAsync(await Step(washer, booking, "complete"));
        Assert.Equal("Completed", Status(job));
        Assert.Equal("Paid", job.GetProperty("job").GetProperty("paymentStatus").GetString());
        Assert.Equal(JsonValueKind.Null, job.GetProperty("customer").ValueKind);

        // The customer sees progress, photos and the receipt.
        var mine = await customer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/me/bookings/{booking}");
        Assert.Equal("Completed", mine.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, mine.GetProperty("arrivedAt").ValueKind);
        Assert.Equal(4, (await customer.Client.GetFromJsonAsync<JsonElement[]>($"/api/v1/me/bookings/{booking}/photos"))!.Length);
        var receipt = await customer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/me/bookings/{booking}/receipt");
        Assert.Equal(7.5m, receipt.GetProperty("amount").GetDecimal());
        Assert.Equal("Cash", receipt.GetProperty("method").GetString());
        Assert.Equal("Express Wash", receipt.GetProperty("lines")[0].GetProperty("name").GetString());
        Assert.False(receipt.GetProperty("voided").GetBoolean());

        // Admin: full history, cash list and per-employee totals.
        var detail = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/bookings/{booking}");
        Assert.Equal(4, detail.GetProperty("photos").GetArrayLength());
        Assert.False(detail.GetProperty("arrival").GetProperty("overridden").GetBoolean());
        Assert.Equal(
            new[] { "Confirmed", "OnTheWay", "Arrived", "ServiceStarted", "Completed" },
            detail.GetProperty("statusHistory").EnumerateArray().Select(s => s.GetProperty("to").GetString()).ToArray());
        Assert.Equal("Employee", detail.GetProperty("statusHistory")[1].GetProperty("actorRole").GetString());

        var cash = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/payments/cash?from={Day}&to={Day}&employeeId={washer.Id}");
        var record = Assert.Single(cash.GetProperty("items").EnumerateArray());
        Assert.Equal(7.5m, cash.GetProperty("totals").GetProperty("confirmedAmount").GetDecimal());
        var summary = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/payments/cash/summary?from={Day}&to={Day}");
        var mineTotal = summary.GetProperty("byEmployee").EnumerateArray().Single(e => e.GetProperty("employeeId").GetGuid() == washer.Id);
        Assert.Equal(7.5m, mineTotal.GetProperty("amount").GetDecimal());

        // Void (audited) → unpaid, receipt flagged; the employee can record again.
        Assert.Equal("payments.reason_required", await (await _admin.PostAsJsonAsync($"/api/v1/admin/payments/{record.Id()}/void", new { })).ErrorCodeAsync());
        var voided = await OkJsonAsync(await _admin.PostAsJsonAsync($"/api/v1/admin/payments/{record.Id()}/void", new { reason = "Counted twice" }));
        Assert.Equal("Voided", voided.GetProperty("status").GetString());
        Assert.Equal("Unpaid", (await customer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/me/bookings/{booking}")).GetProperty("paymentStatus").GetString());
        Assert.True((await customer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/me/bookings/{booking}/receipt")).GetProperty("voided").GetBoolean());
        await OkJsonAsync(await PayAsync(washer, booking, 7.5m), HttpStatusCode.Created);
        cash = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/payments/cash?bookingId={booking}");
        Assert.Equal(2, cash.GetProperty("total").GetInt32());
        Assert.Equal(1, cash.GetProperty("totals").GetProperty("voidedCount").GetInt32());
    }

    [Fact]
    public async Task Jobs_are_visible_only_to_the_assigned_employee()
    {
        var world = await CreateWorldAsync();
        var washer = await WasherOnShiftAsync(10, 12);
        var customer = await CreateCustomerAsync(world);
        var booking = await BookAsync(customer, world, 11);
        var other = await WasherOnShiftAsync(16, 18);

        SetTime(10, 30);
        Assert.Empty((await other.Client.GetFromJsonAsync<JsonElement[]>($"/api/v1/employee/bookings?date={Day}"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"/api/v1/employee/bookings/{booking}")).StatusCode);
        Assert.Equal("bookings.not_found", await (await Step(other, booking, "on-the-way")).ErrorCodeAsync());
        Assert.Equal("payments.booking_not_found", await (await PayAsync(other, booking, 7.5m)).ErrorCodeAsync());

        // Other roles are refused by policy.
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.Client.GetAsync($"/api/v1/employee/bookings/{booking}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _admin.PostAsJsonAsync($"/api/v1/employee/bookings/{booking}/on-the-way", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await washer.Client.GetAsync("/api/v1/admin/payments/cash")).StatusCode);

        // A deactivated employee loses access to their jobs.
        var me = await washer.Client.GetFromJsonAsync<JsonElement>("/api/v1/employee/me");
        await _admin.PutAsJsonAsync($"/api/v1/admin/employees/{washer.Id}", new
        {
            employeeCode = me.GetProperty("employeeCode").GetString(), fullName = "Field Washer", isActive = false,
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await washer.Client.GetAsync($"/api/v1/employee/bookings?date={Day}")).StatusCode);
    }

    [Fact]
    public async Task Admin_overrides_arrival_and_can_cancel_a_visit_under_way()
    {
        var world = await CreateWorldAsync();
        var washer = await WasherOnShiftAsync(10, 18);
        var customer = await CreateCustomerAsync(world);
        var first = await BookAsync(customer, world, 11);
        var second = await BookAsync(await CreateCustomerAsync(world), world, 13);

        SetTime(10, 30);
        await OkJsonAsync(await Step(washer, first, "on-the-way"));
        Assert.Equal("bookings.gps_inaccurate", await (await Arrive(washer, first, world.Lat, world.Lng, accuracy: 300)).ErrorCodeAsync());
        Assert.Equal("bookings.not_changeable", await (await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{first}/reschedule", new { startsAt = At(15) })).ErrorCodeAsync());

        Assert.Equal("bookings.reason_required", await (await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{first}/arrival-override", new { })).ErrorCodeAsync());
        var overridden = await OkJsonAsync(await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{first}/arrival-override", new { reason = "No GPS in the basement" }));
        Assert.Equal("Arrived", overridden.GetProperty("booking").GetProperty("status").GetString());
        Assert.True(overridden.GetProperty("arrival").GetProperty("overridden").GetBoolean());
        Assert.Equal("Admin", overridden.GetProperty("statusHistory").EnumerateArray().Last().GetProperty("actorRole").GetString());
        Assert.Equal("No GPS in the basement", overridden.GetProperty("statusHistory").EnumerateArray().Last().GetProperty("reason").GetString());

        // The customer cancelled by phone while the washer was on the way to the second job.
        Assert.Equal("bookings.another_job_active", await (await Step(washer, second, "on-the-way")).ErrorCodeAsync());
        await OkJsonAsync(await Step(washer, first, "customer-unavailable", new { reason = "Nobody answered" }));
        SetTime(12);
        await OkJsonAsync(await Step(washer, second, "on-the-way"));
        var cancelled = await OkJsonAsync(await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{second}/cancel", new { reason = "Customer called" }));
        Assert.Equal("Cancelled", cancelled.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("bookings.step_not_allowed", await (await Arrive(washer, second, world.Lat, world.Lng)).ErrorCodeAsync());
    }

    [Fact]
    public async Task Customer_unavailable_ends_the_visit_without_payment()
    {
        var world = await CreateWorldAsync();
        var washer = await WasherOnShiftAsync(10, 14);
        var booking = await BookAsync(await CreateCustomerAsync(world), world, 11);

        SetTime(10, 45);
        await OkJsonAsync(await Step(washer, booking, "on-the-way"));
        Assert.Equal("bookings.step_not_allowed", await (await Step(washer, booking, "customer-unavailable", new { reason = "x" })).ErrorCodeAsync());
        await OkJsonAsync(await Arrive(washer, booking, world.Lat, world.Lng));
        Assert.Equal("bookings.reason_required", await (await Step(washer, booking, "customer-unavailable", new { reason = " " })).ErrorCodeAsync());
        var job = await OkJsonAsync(await Step(washer, booking, "customer-unavailable", new { reason = "Car not at the address" }));
        Assert.Equal("CustomerUnavailable", Status(job));
        Assert.Equal("payments.not_collectable", await (await PayAsync(washer, booking, 7.5m)).ErrorCodeAsync());
        Assert.Equal("bookings.step_not_allowed", await (await Step(washer, booking, "start")).ErrorCodeAsync());
    }

    [Fact]
    public async Task Admin_records_cash_for_the_employee_and_service_settings_apply()
    {
        var world = await CreateWorldAsync();
        var washer = await WasherOnShiftAsync(10, 14);
        var booking = await BookAsync(await CreateCustomerAsync(world), world, 12);
        var original = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/admin/service-settings");
        Assert.Equal(100, original.GetProperty("arrivalRadiusMeters").GetInt32());

        try
        {
            var invalid = await _admin.PutAsJsonAsync("/api/v1/admin/service-settings", new
            {
                arrivalRadiusMeters = 5, maxGpsAccuracyMeters = 50, minBeforePhotos = 2, minAfterPhotos = 2, maxPhotosPerKind = 10,
                maxPhotoSizeMb = 10, onTheWayLeadMinutes = 180, contactVisibleBeforeMinutes = 120,
            });
            Assert.Equal("bookings.service_settings_invalid", await invalid.ErrorCodeAsync());

            // No photos required and a wider radius.
            await OkJsonAsync(await _admin.PutAsJsonAsync("/api/v1/admin/service-settings", new
            {
                arrivalRadiusMeters = 2000, maxGpsAccuracyMeters = 50, minBeforePhotos = 0, minAfterPhotos = 0, maxPhotosPerKind = 10,
                maxPhotoSizeMb = 10, onTheWayLeadMinutes = 60, contactVisibleBeforeMinutes = 30,
            }));

            SetTime(10, 30);
            Assert.Equal("bookings.too_early", await (await Step(washer, booking, "on-the-way")).ErrorCodeAsync());
            SetTime(11, 15);
            await OkJsonAsync(await Step(washer, booking, "on-the-way"));
            await OkJsonAsync(await Arrive(washer, booking, world.Lat + 0.01, world.Lng));
            await OkJsonAsync(await Step(washer, booking, "start"));
            await OkJsonAsync(await Step(washer, booking, "complete"));
        }
        finally
        {
            await _admin.PutAsJsonAsync("/api/v1/admin/service-settings", original);
        }

        Assert.Equal("payments.reason_required", await (await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking}/cash-payment", new { amount = 7.5m })).ErrorCodeAsync());
        var recorded = await OkJsonAsync(
            await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking}/cash-payment", new { amount = 7.5m, reason = "Phone battery died" }),
            HttpStatusCode.Created);
        Assert.Equal("Admin", recorded.GetProperty("payment").GetProperty("recordedBy").GetString());
        Assert.Equal(washer.Id, recorded.GetProperty("payment").GetProperty("employee").Id());
        Assert.Equal("Paid", (await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/bookings/{booking}")).GetProperty("booking").GetProperty("paymentStatus").GetString());
    }
}
