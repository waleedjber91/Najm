using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Najm.IntegrationTests.Infrastructure;
using Najm.Modules.Bookings.Application;
using Najm.Modules.Communications.Application;

namespace Najm.IntegrationTests.Engagement;

/// <summary>
/// Phase 6: notifications (in-app, push, WhatsApp through fake providers), reminders, ratings, coupons and
/// Contact Us. Background delivery is off in tests; <see cref="DispatchAllAsync"/> runs it on demand.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class EngagementTests(NajmApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Amman = TimeSpan.FromHours(3);
    private static int _dateCounter;

    private readonly DateOnly _date = new DateOnly(2034, 3, 2).AddDays(Interlocked.Increment(ref _dateCounter) * 2);
    private WebApplicationFactory<Program> _timed = null!;
    private FakeTimeProvider _clock = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        (_timed, _clock) = factory.WithClockAndSettings(new Dictionary<string, string>());
        _clock.SetUtcNow(Local(_date.AddDays(-2), 9).ToUniversalTime());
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

    // ---------- setup ----------

    private sealed record World(Guid VehicleCategoryId, Guid MakeId, Guid ModelId, Guid ColorId, Guid PackageId, double Lat, double Lng);

    private sealed record Customer(HttpClient Client, Guid Id, Guid AddressId, Guid VehicleId);

    private sealed record Washer(Guid Id, Guid UserId, HttpClient Client);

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
        var vehicle = await AddVehicleAsync(client, world);
        return new Customer(client, auth.GetProperty("user").GetProperty("id").GetGuid(), address, vehicle);
    }

    private static async Task<Guid> AddVehicleAsync(HttpClient client, World world) =>
        (await client.CreateAsync("/api/v1/me/vehicles", new
        {
            vehicleCategoryId = world.VehicleCategoryId,
            makeId = world.MakeId,
            modelId = world.ModelId,
            colorId = world.ColorId,
            year = 2020,
            plateNumber = $"30-{Random.Shared.Next(10000, 99999)}",
        })).Id();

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
        return new Washer(id, auth.GetProperty("user").GetProperty("id").GetGuid(), client);
    }

    private static object Item(Customer customer, World world, DateTimeOffset startsAt, Guid? vehicleId = null) =>
        new { vehicleId = vehicleId ?? customer.VehicleId, packageId = world.PackageId, extraIds = Array.Empty<Guid>(), startsAt };

    private static async Task<HttpResponseMessage> BookAsync(Customer customer, string? couponCode, params object[] items) =>
        await customer.Client.PostAsJsonAsync("/api/v1/bookings", new { location = new { addressId = customer.AddressId }, items, couponCode });

    private async Task<JsonElement> BookOkAsync(Customer customer, World world, int hour, string? couponCode = null)
    {
        var body = await OkJsonAsync(await BookAsync(customer, couponCode, Item(customer, world, At(hour))), HttpStatusCode.Created);
        return body.GetProperty("bookings")[0];
    }

    private static Task<HttpResponseMessage> Step(Washer washer, Guid booking, string step, object? body = null) =>
        washer.Client.PostAsJsonAsync($"/api/v1/employee/bookings/{booking}/{step}", body ?? new { });

    private static async Task<JsonElement> OkJsonAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonElement.Parse(text);
    }

    /// <summary>Runs background delivery until nothing is left (other tests may have queued notifications too).</summary>
    private async Task DispatchAllAsync()
    {
        for (var i = 0; i < 200; i++)
        {
            await using var scope = _timed.Services.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<NotificationDispatcher>().RunOnceAsync(CancellationToken.None) == 0)
            {
                return;
            }
        }
    }

    private async Task<int> RunRemindersAsync()
    {
        await using var scope = _timed.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BookingReminderJob>().RunOnceAsync(CancellationToken.None);
    }

    private static async Task<JsonElement[]> InboxAsync(HttpClient client, string language = "en")
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/notifications?pageSize=50");
        request.Headers.Add("Accept-Language", language);
        var page = await OkJsonAsync(await client.SendAsync(request));
        return page.GetProperty("items").EnumerateArray().ToArray();
    }

    private static string[] Events(IEnumerable<JsonElement> items) => items.Select(n => n.GetProperty("event").GetString()!).ToArray();

    private async Task<JsonElement[]> DeliveriesAsync(Guid userId) =>
        (await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/notifications/deliveries?userId={userId}&pageSize=100")))
        .GetProperty("items").EnumerateArray().ToArray();

    private static string NewCode(string prefix) => prefix + Random.Shared.Next(100000, 999999).ToString(CultureInfo.InvariantCulture);

    private async Task<JsonElement> CreateCouponAsync(string code, object coupon) =>
        await OkJsonAsync(await _admin.PostAsJsonAsync("/api/v1/admin/coupons", new { code, coupon }), HttpStatusCode.Created);

    // ---------- notifications ----------

    [Fact]
    public async Task Booking_and_visit_send_in_app_push_and_whatsapp_notifications()
    {
        var world = await CreateWorldAsync();
        var washer = await WasherOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);
        var booking = (await BookOkAsync(customer, world, 11)).Id();
        await DispatchAllAsync();

        // Confirmation for the customer, the new job for the washer (in their language: employees get Arabic texts too).
        var inbox = await InboxAsync(customer.Client);
        var confirmed = Assert.Single(inbox);
        Assert.Equal("booking.confirmed", confirmed.GetProperty("event").GetString());
        Assert.Equal("Booking confirmed", confirmed.GetProperty("title").GetString());
        Assert.Contains("11:00 AM", confirmed.GetProperty("body").GetString(), StringComparison.Ordinal);
        Assert.Equal(booking, confirmed.GetProperty("bookingId").GetGuid());
        Assert.Equal("تم تأكيد الحجز", (await InboxAsync(customer.Client, "ar"))[0].GetProperty("title").GetString());
        Assert.Equal(["job.assigned"], Events(await InboxAsync(washer.Client)));

        // No phone registered yet: push skipped; WhatsApp went out (fake provider).
        var deliveries = await DeliveriesAsync(customer.Id);
        Assert.Equal("Skipped", deliveries.Single(d => d.GetProperty("channel").GetString() == "Push").GetProperty("status").GetString());
        Assert.Equal("no_device", deliveries.Single(d => d.GetProperty("channel").GetString() == "Push").GetProperty("lastError").GetString());
        Assert.Equal("Sent", deliveries.Single(d => d.GetProperty("channel").GetString() == "WhatsApp").GetProperty("status").GetString());

        // Register a phone; later notifications are pushed to it.
        Assert.Equal("communications.device_invalid", await (await customer.Client.PutAsJsonAsync("/api/v1/me/devices", new { token = "abc", platform = "windows" })).ErrorCodeAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await customer.Client.PutAsJsonAsync("/api/v1/me/devices", new { token = "fcm-" + Guid.NewGuid(), platform = "ios" })).StatusCode);

        // An admin-edited template is used from then on; placeholders are checked.
        var invalid = await _admin.PutAsJsonAsync("/api/v1/admin/notification-templates/visit.on_the_way", new
        {
            title = new { en = "On the way", ar = "في الطريق" },
            body = new { en = "{employee} {unknown}", ar = "{employee}" },
            inApp = true, push = true, whatsApp = false, sms = false,
        });
        Assert.Equal("communications.template_invalid", await invalid.ErrorCodeAsync());
        var custom = await OkJsonAsync(await _admin.PutAsJsonAsync("/api/v1/admin/notification-templates/visit.on_the_way", new
        {
            title = new { en = "Washer coming", ar = "الغسّال قادم" },
            body = new { en = "{employee} is coming for {reference}", ar = "{employee} قادم للحجز {reference}" },
            inApp = true, push = true, whatsApp = false, sms = false,
        }));
        Assert.True(custom.GetProperty("isCustomized").GetBoolean());

        try
        {
            SetTime(10, 30);
            await OkJsonAsync(await Step(washer, booking, "on-the-way"));
            await DispatchAllAsync();
            var onTheWay = (await InboxAsync(customer.Client))[0];
            Assert.Equal("Washer coming", onTheWay.GetProperty("title").GetString());
            Assert.StartsWith("Field Washer is coming for ", onTheWay.GetProperty("body").GetString(), StringComparison.Ordinal);

            var latest = (await DeliveriesAsync(customer.Id)).Where(d => d.GetProperty("event").GetString() == "visit.on_the_way").ToArray();
            var push = Assert.Single(latest);
            Assert.Equal("Push", push.GetProperty("channel").GetString());
            Assert.Equal("Sent", push.GetProperty("status").GetString());
            Assert.Equal("1 device(s)", push.GetProperty("recipient").GetString());
        }
        finally
        {
            var reset = await OkJsonAsync(await _admin.DeleteAsync("/api/v1/admin/notification-templates/visit.on_the_way"));
            Assert.False(reset.GetProperty("isCustomized").GetBoolean());
        }

        // Read state.
        var page = await OkJsonAsync(await customer.Client.GetAsync("/api/v1/me/notifications"));
        Assert.Equal(2, page.GetProperty("unread").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, (await customer.Client.PostAsync($"/api/v1/me/notifications/{page.GetProperty("items")[0].Id()}/read", null)).StatusCode);
        Assert.Equal(1, (await OkJsonAsync(await customer.Client.GetAsync("/api/v1/me/notifications"))).GetProperty("unread").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await washer.Client.PostAsync($"/api/v1/me/notifications/{page.GetProperty("items")[0].Id()}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await customer.Client.PostAsync("/api/v1/me/notifications/read-all", null)).StatusCode);
        Assert.Equal(0, (await OkJsonAsync(await customer.Client.GetAsync("/api/v1/me/notifications"))).GetProperty("unread").GetInt32());
    }

    [Fact]
    public async Task Employees_are_told_when_jobs_move_and_customers_when_bookings_change()
    {
        var world = await CreateWorldAsync();
        var first = await WasherOnShiftAsync(10, 18);
        var customer = await CreateCustomerAsync(world);
        var booking = (await BookOkAsync(customer, world, 11)).Id();
        var second = await WasherOnShiftAsync(10, 18);

        // Admin moves the job to the other washer, then moves it to a later time with the same washer.
        await OkJsonAsync(await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking}/assign", new { employeeId = second.Id }));
        await OkJsonAsync(await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking}/reschedule", new { startsAt = At(13), employeeId = second.Id }));
        await DispatchAllAsync();

        // The fake clock does not move, so notifications from one test share a timestamp: compare without order.
        Assert.Equal(["job.assigned", "job.removed"], Events(await InboxAsync(first.Client)).Order());
        Assert.Equal(["job.assigned", "job.rescheduled"], Events(await InboxAsync(second.Client)).Order());
        var customerInbox = await InboxAsync(customer.Client);
        Assert.Equal(["booking.confirmed", "booking.rescheduled"], Events(customerInbox).Order());
        Assert.Contains("1:00 PM", customerInbox.Single(n => n.GetProperty("event").GetString() == "booking.rescheduled").GetProperty("body").GetString(), StringComparison.Ordinal);

        await OkJsonAsync(await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/cancel", new { }));
        await DispatchAllAsync();
        Assert.Contains("booking.cancelled", Events(await InboxAsync(customer.Client)));
        Assert.Contains("job.removed", Events(await InboxAsync(second.Client)));
    }

    [Fact]
    public async Task Reminders_go_out_once_at_each_configured_time()
    {
        var settings = await OkJsonAsync(await _admin.GetAsync("/api/v1/admin/notification-settings"));
        Assert.Equal(1440, settings.GetProperty("firstReminderMinutes").GetInt32());
        Assert.Equal(120, settings.GetProperty("secondReminderMinutes").GetInt32());
        Assert.True(settings.GetProperty("channels").GetProperty("push").GetBoolean());
        Assert.False(settings.GetProperty("channels").GetProperty("sms").GetBoolean());
        Assert.Equal("communications.settings_invalid", await (await _admin.PutAsJsonAsync("/api/v1/admin/notification-settings", new { firstReminderMinutes = -1, secondReminderMinutes = 120 })).ErrorCodeAsync());

        var world = await CreateWorldAsync();
        await WasherOnShiftAsync(10, 18);
        var customer = await CreateCustomerAsync(world);
        var booking = (await BookOkAsync(customer, world, 16)).Id();

        SetTime(_date.AddDays(-1), 15, 0);
        Assert.Equal(0, await RunRemindersAsync());
        SetTime(_date.AddDays(-1), 16, 5);
        Assert.Equal(1, await RunRemindersAsync());
        Assert.Equal(0, await RunRemindersAsync());
        SetTime(14, 10);
        Assert.Equal(1, await RunRemindersAsync());
        SetTime(14, 50);
        Assert.Equal(0, await RunRemindersAsync());

        await DispatchAllAsync();
        var reminders = (await InboxAsync(customer.Client)).Where(n => n.GetProperty("event").GetString() == "booking.reminder").ToArray();
        Assert.Equal(2, reminders.Length);
        Assert.All(reminders, r => Assert.Equal(booking, r.GetProperty("bookingId").GetGuid()));
        Assert.Contains("4:00 PM", reminders[0].GetProperty("body").GetString(), StringComparison.Ordinal);
    }

    // ---------- ratings ----------

    [Fact]
    public async Task Customers_rate_completed_bookings_once_and_admins_see_the_average()
    {
        await OkJsonAsync(await _admin.PutAsJsonAsync("/api/v1/admin/service-settings", new
        {
            arrivalRadiusMeters = 100, maxGpsAccuracyMeters = 50, minBeforePhotos = 0, minAfterPhotos = 0,
            maxPhotosPerKind = 10, maxPhotoSizeMb = 10, onTheWayLeadMinutes = 180, contactVisibleBeforeMinutes = 120,
        }));
        try
        {
            var world = await CreateWorldAsync();
            var washer = await WasherOnShiftAsync(10, 14);
            var customer = await CreateCustomerAsync(world);
            var booking = (await BookOkAsync(customer, world, 11)).Id();

            Assert.Equal("bookings.rating_not_allowed", await (await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/rating", new { score = 5 })).ErrorCodeAsync());

            SetTime(10, 30);
            await OkJsonAsync(await Step(washer, booking, "on-the-way"));
            await OkJsonAsync(await Step(washer, booking, "arrive", new { latitude = world.Lat, longitude = world.Lng, accuracyMeters = 5 }));
            await OkJsonAsync(await Step(washer, booking, "start"));
            await OkJsonAsync(await Step(washer, booking, "complete"));

            Assert.Equal(HttpStatusCode.NotFound, (await customer.Client.GetAsync($"/api/v1/me/bookings/{booking}/rating")).StatusCode);
            Assert.Equal("bookings.rating_invalid", await (await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/rating", new { score = 6 })).ErrorCodeAsync());
            var rating = await OkJsonAsync(await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/rating", new { score = 2, comment = "  Missed a spot  " }), HttpStatusCode.Created);
            Assert.Equal("Missed a spot", rating.GetProperty("comment").GetString());
            Assert.Equal("bookings.already_rated", await (await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/rating", new { score = 5 })).ErrorCodeAsync());
            Assert.Equal(2, (await OkJsonAsync(await customer.Client.GetAsync($"/api/v1/me/bookings/{booking}/rating"))).GetProperty("score").GetInt32());

            var other = await CreateCustomerAsync(world);
            Assert.Equal("bookings.not_found", await (await other.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking}/rating", new { score = 5 })).ErrorCodeAsync());

            // Admin: per-employee list with summary; low scores can be filtered.
            var page = await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/ratings?employeeId={washer.Id}&maxScore=2"));
            var item = Assert.Single(page.GetProperty("items").EnumerateArray());
            Assert.Equal(booking, item.GetProperty("bookingId").GetGuid());
            Assert.Equal("Rana Customer", item.GetProperty("customer").GetProperty("name").GetString());
            Assert.Equal(2.0, page.GetProperty("summary").GetProperty("average").GetDouble());
            Assert.Equal([0, 1, 0, 0, 0], page.GetProperty("summary").GetProperty("distribution").EnumerateArray().Select(x => x.GetInt32()).ToArray());
            Assert.Equal(2, (await OkJsonAsync(await _admin.GetAsync($"/api/v1/admin/bookings/{booking}"))).GetProperty("rating").GetProperty("score").GetInt32());

            // The completion notification invites the rating.
            await DispatchAllAsync();
            Assert.Contains("visit.completed", Events(await InboxAsync(customer.Client)));
        }
        finally
        {
            await OkJsonAsync(await _admin.PutAsJsonAsync("/api/v1/admin/service-settings", new
            {
                arrivalRadiusMeters = 100, maxGpsAccuracyMeters = 50, minBeforePhotos = 2, minAfterPhotos = 2,
                maxPhotosPerKind = 10, maxPhotoSizeMb = 10, onTheWayLeadMinutes = 180, contactVisibleBeforeMinutes = 120,
            }));
        }
    }

    // ---------- coupons ----------

    [Fact]
    public async Task Coupons_discount_the_checkout_respect_limits_and_show_on_the_receipt()
    {
        var world = await CreateWorldAsync();
        var washer = await WasherOnShiftAsync(10, 18);
        var customer = await CreateCustomerAsync(world);

        var code = NewCode("TEN");
        Assert.Equal("promotions.code_invalid", await (await _admin.PostAsJsonAsync("/api/v1/admin/coupons", new { code = "a b", coupon = new { discountType = "Percentage", value = 10 } })).ErrorCodeAsync());
        Assert.Equal("promotions.values_invalid", await (await _admin.PostAsJsonAsync("/api/v1/admin/coupons", new { code = NewCode("BAD"), coupon = new { discountType = "Percentage", value = 120 } })).ErrorCodeAsync());
        var coupon = await CreateCouponAsync(code.ToLowerInvariant(), new
        {
            description = new { en = "10% off", ar = "خصم 10%" },
            discountType = "Percentage", value = 10, maxDiscount = 5, maxPerCustomer = 1, maxRedemptions = 100,
        });
        Assert.Equal(code, coupon.GetProperty("code").GetString());
        Assert.Equal("promotions.code_taken", await (await _admin.PostAsJsonAsync("/api/v1/admin/coupons", new { code, coupon = new { discountType = "FixedAmount", value = 1 } })).ErrorCodeAsync());

        // Quote, then book with the coupon.
        var quote = await OkJsonAsync(await customer.Client.PostAsJsonAsync("/api/v1/bookings/quote", new
        {
            items = new[] { new { vehicleId = customer.VehicleId, packageId = world.PackageId, extraIds = Array.Empty<Guid>() } },
            couponCode = code,
        }));
        Assert.Equal(7.5m, quote.GetProperty("subtotal").GetDecimal());
        Assert.Equal(0.75m, quote.GetProperty("discount").GetDecimal());
        Assert.Equal(6.75m, quote.GetProperty("total").GetDecimal());
        Assert.Equal("promotions.coupon_invalid", await (await customer.Client.PostAsJsonAsync("/api/v1/bookings/quote", new
        {
            items = new[] { new { vehicleId = customer.VehicleId, packageId = world.PackageId } },
            couponCode = "NOPE-" + code,
        })).ErrorCodeAsync());

        var booked = await BookOkAsync(customer, world, 11, code);
        Assert.Equal(7.5m, booked.GetProperty("subtotal").GetDecimal());
        Assert.Equal(0.75m, booked.GetProperty("discount").GetDecimal());
        Assert.Equal(6.75m, booked.GetProperty("totalPrice").GetDecimal());
        Assert.Equal(code, booked.GetProperty("couponCode").GetString());

        // One use per customer; a failed coupon books nothing.
        var second = await AddVehicleAsync(customer.Client, world);
        var again = await BookAsync(customer, code, Item(customer, world, At(13), second));
        Assert.Equal("promotions.coupon_already_used", await again.ErrorCodeAsync());
        Assert.Single((await customer.Client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/bookings"))!);

        // The cash due and the receipt reflect the discount.
        SetTime(10, 30);
        await OkJsonAsync(await Step(washer, booked.Id(), "on-the-way"));
        await OkJsonAsync(await Step(washer, booked.Id(), "arrive", new { latitude = world.Lat, longitude = world.Lng, accuracyMeters = 5 }));
        var payment = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/employee/bookings/{booked.Id()}/cash-payment") { Content = JsonContent.Create(new { amount = 7.5m }) };
        payment.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal("payments.amount_mismatch", await (await washer.Client.SendAsync(payment)).ErrorCodeAsync());
        payment = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/employee/bookings/{booked.Id()}/cash-payment") { Content = JsonContent.Create(new { amount = 6.75m }) };
        payment.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var receipt = (await OkJsonAsync(await washer.Client.SendAsync(payment), HttpStatusCode.Created)).GetProperty("receipt");
        Assert.Equal(6.75m, receipt.GetProperty("amount").GetDecimal());
        var discountLine = receipt.GetProperty("lines").EnumerateArray().Last();
        Assert.Equal($"Discount ({code})", discountLine.GetProperty("name").GetString());
        Assert.Equal(-0.75m, discountLine.GetProperty("price").GetDecimal());

        var listed = (await _admin.GetFromJsonAsync<JsonElement[]>($"/api/v1/admin/coupons?search={code}"))!.Single();
        Assert.Equal(1, listed.GetProperty("redemptions").GetInt32());
    }

    [Fact]
    public async Task Coupon_rules_and_cancellation_release()
    {
        var world = await CreateWorldAsync();
        await WasherOnShiftAsync(10, 18);
        var customer = await CreateCustomerAsync(world);
        var secondVehicle = await AddVehicleAsync(customer.Client, world);

        // A fixed amount is split across the vehicles of one checkout.
        var fixedCode = NewCode("ONE");
        await CreateCouponAsync(fixedCode, new { discountType = "FixedAmount", value = 1, maxPerCustomer = 1, firstBookingOnly = true });
        var created = await OkJsonAsync(
            await BookAsync(customer, fixedCode, Item(customer, world, At(11)), Item(customer, world, At(13), secondVehicle)),
            HttpStatusCode.Created);
        var bookings = created.GetProperty("bookings").EnumerateArray().ToArray();
        Assert.Equal(1m, bookings.Sum(b => b.GetProperty("discount").GetDecimal()));
        Assert.Equal(14m, bookings.Sum(b => b.GetProperty("totalPrice").GetDecimal()));

        // Cancelling one booking keeps the use; cancelling all of them gives it back.
        await OkJsonAsync(await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{bookings[0].Id()}/cancel", new { }));
        Assert.Equal(1, (await _admin.GetFromJsonAsync<JsonElement[]>($"/api/v1/admin/coupons?search={fixedCode}"))!.Single().GetProperty("redemptions").GetInt32());
        await OkJsonAsync(await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{bookings[1].Id()}/cancel", new { }));
        Assert.Equal(0, (await _admin.GetFromJsonAsync<JsonElement[]>($"/api/v1/admin/coupons?search={fixedCode}"))!.Single().GetProperty("redemptions").GetInt32());

        // First-booking coupons: this customer has no active bookings again, so it applies; another booking ends that.
        var booked = await BookOkAsync(customer, world, 11, fixedCode);
        Assert.Equal(1m, booked.GetProperty("discount").GetDecimal());
        var firstOnly = NewCode("NEW");
        await CreateCouponAsync(firstOnly, new { discountType = "FixedAmount", value = 2, firstBookingOnly = true });
        Assert.Equal("promotions.coupon_first_booking_only", await (await BookAsync(customer, firstOnly, Item(customer, world, At(14), secondVehicle))).ErrorCodeAsync());

        // Minimum order, dates, active flag, total uses.
        var minCode = NewCode("MIN");
        await CreateCouponAsync(minCode, new { discountType = "FixedAmount", value = 2, minSubtotal = 10 });
        Assert.Equal("promotions.coupon_min_amount", await (await BookAsync(customer, minCode, Item(customer, world, At(14), secondVehicle))).ErrorCodeAsync());

        var later = NewCode("SOON");
        await CreateCouponAsync(later, new { discountType = "Percentage", value = 50, validFrom = At(0).AddDays(10) });
        Assert.Equal("promotions.coupon_expired", await (await BookAsync(customer, later, Item(customer, world, At(14), secondVehicle))).ErrorCodeAsync());

        var off = NewCode("OFF");
        var offCoupon = await CreateCouponAsync(off, new { discountType = "Percentage", value = 50, isActive = false });
        Assert.Equal("promotions.coupon_invalid", await (await BookAsync(customer, off, Item(customer, world, At(14), secondVehicle))).ErrorCodeAsync());
        var updated = await OkJsonAsync(await _admin.PutAsJsonAsync($"/api/v1/admin/coupons/{offCoupon.Id()}", new { discountType = "Percentage", value = 50, maxRedemptions = 1, isActive = true }));
        Assert.True(updated.GetProperty("isActive").GetBoolean());
        var half = await OkJsonAsync(await BookAsync(customer, off, Item(customer, world, At(14), secondVehicle)), HttpStatusCode.Created);
        Assert.Equal(3.75m, half.GetProperty("bookings")[0].GetProperty("discount").GetDecimal());
        var someoneElse = await CreateCustomerAsync(world);
        Assert.Equal("promotions.coupon_used_up", await (await BookAsync(someoneElse, off, Item(someoneElse, world, At(16)))).ErrorCodeAsync());
    }

    // ---------- contact ----------

    [Fact]
    public async Task Contact_us_is_configured_by_admins_and_public_in_both_languages()
    {
        Assert.Equal("communications.contact_invalid", await (await _admin.PutAsJsonAsync("/api/v1/admin/contact", new { email = "not-an-email" })).ErrorCodeAsync());
        Assert.Equal("communications.contact_invalid", await (await _admin.PutAsJsonAsync("/api/v1/admin/contact", new { whatsApp = "0791234567" })).ErrorCodeAsync());

        var saved = await OkJsonAsync(await _admin.PutAsJsonAsync("/api/v1/admin/contact", new
        {
            whatsApp = "+962 79 123 4567",
            phone = "+96265000000",
            email = "help@example.com",
            website = "https://example.com",
            address = new { en = "Abdoun, Amman", ar = "عبدون، عمّان" },
            workingHours = new { en = "Daily 10 AM–8 PM", ar = "يومياً 10 صباحاً – 8 مساءً" },
        }));
        Assert.Equal("+962791234567", saved.GetProperty("whatsApp").GetString());

        using var anonymous = _timed.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/contact");
        request.Headers.Add("Accept-Language", "ar");
        var contact = await OkJsonAsync(await anonymous.SendAsync(request));
        Assert.Equal("عبدون، عمّان", contact.GetProperty("address").GetString());
        Assert.Equal("help@example.com", contact.GetProperty("email").GetString());
        Assert.Equal(JsonValueKind.Null, contact.GetProperty("message").ValueKind);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/me/notifications")).StatusCode);
    }
}
