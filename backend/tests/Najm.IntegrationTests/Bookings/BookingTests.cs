using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Bookings;

/// <summary>
/// Booking flows on a host with a controllable clock. Each test plans on its own future date (employees are global,
/// and all tests share one database). Customers sign in on the timed host so their tokens match its clock.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class BookingTests(NajmApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Amman = TimeSpan.FromHours(3);
    private static int _dateCounter;

    private readonly DateOnly _date = new DateOnly(2032, 3, 2).AddDays(Interlocked.Increment(ref _dateCounter) * 2);
    private WebApplicationFactory<Program> _timed = null!;
    private FakeTimeProvider _clock = null!;
    private HttpClient _admin = null!;
    private HttpClient _guest = null!;

    public async Task InitializeAsync()
    {
        (_timed, _clock) = factory.WithClockAndSettings(new Dictionary<string, string>());
        _clock.SetUtcNow(Local(_date.AddDays(-1), 9).ToUniversalTime());
        _guest = _timed.CreateClient();
        // Sign the admin in on the real-clock host: OTP challenges dated in the fake future would block
        // later real-time sign-ins of the same mobile (cooldown/hourly limit).
        using var realAdmin = await factory.AdminClientAsync();
        _admin = _timed.CreateClient();
        _admin.DefaultRequestHeaders.Authorization = realAdmin.DefaultRequestHeaders.Authorization;
    }

    public async Task DisposeAsync()
    {
        _admin.Dispose();
        _guest.Dispose();
        await _timed.DisposeAsync();
    }

    private static DateTimeOffset Local(DateOnly date, int hour, int minute = 0) =>
        new(date.ToDateTime(new TimeOnly(hour, minute)), Amman);

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private DateTimeOffset At(int hour, int minute = 0) => Local(_date, hour, minute);

    // ---------- setup helpers ----------

    private sealed record World(Guid VehicleCategoryId, Guid MakeId, Guid ModelId, Guid ColorId, Guid PackageId, Guid ExtraId, double Lat, double Lng);

    private sealed record Customer(HttpClient Client, Guid Id, Guid AddressId, Guid[] VehicleIds);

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
        var extra = (await _admin.CreateAsync("/api/v1/admin/catalog/extras", new
        {
            nameEn = "Tyre shine",
            nameAr = "تلميع الإطارات",
            descriptionEn = (string?)null,
            descriptionAr = (string?)null,
            prices = new[] { new { vehicleCategoryId = refs.CategoryId, price = 1.25m, durationMinutes = 5 } },
        })).Id();
        var (_, lat, lng) = await _admin.CreateAreaAsync(TestData.Unique("Area"));
        return new World(refs.CategoryId, refs.MakeId, refs.ModelId, refs.ColorId, package, extra, lat, lng);
    }

    private async Task<Customer> CreateCustomerAsync(World world, int vehicles = 1)
    {
        var client = _timed.CreateClient();
        var auth = await client.SignInAsync(NajmApiFactory.NewMobile());
        client.WithBearer(auth.GetProperty("accessToken").GetString()!);
        var id = auth.GetProperty("user").GetProperty("id").GetGuid();
        var address = (await client.CreateAsync("/api/v1/me/addresses", new
        {
            label = "Home",
            latitude = world.Lat,
            longitude = world.Lng,
            street = "Test street",
            buildingNumber = "12",
        })).Id();
        var vehicleIds = new List<Guid>();
        for (var i = 0; i < vehicles; i++)
        {
            vehicleIds.Add((await client.CreateAsync("/api/v1/me/vehicles", new
            {
                vehicleCategoryId = world.VehicleCategoryId,
                makeId = world.MakeId,
                modelId = world.ModelId,
                colorId = world.ColorId,
                year = 2020,
                plateNumber = $"{i + 10}-{Random.Shared.Next(10000, 99999)}",
            })).Id());
        }

        return new Customer(client, id, address, [.. vehicleIds]);
    }

    private async Task<Guid> EmployeeOnShiftAsync(int fromHour = 10, int toHour = 20)
    {
        var employee = (await _admin.CreateAsync("/api/v1/admin/employees", new
        {
            mobile = NajmApiFactory.NewMobile(),
            employeeCode = "B-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            fullName = "Booking Employee",
        })).Id();
        await _admin.CreateAsync($"/api/v1/admin/employees/{employee}/shifts", new { startsAt = At(fromHour), endsAt = At(toHour) });
        return employee;
    }

    private static object Item(Guid vehicleId, Guid packageId, DateTimeOffset startsAt, params Guid[] extraIds) =>
        new { vehicleId, packageId, extraIds, startsAt };

    private static Task<HttpResponseMessage> BookAsync(Customer customer, string? idempotencyKey = null, params object[] items)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/bookings")
        {
            Content = JsonContent.Create(new { location = new { addressId = customer.AddressId }, items, notes = "Ring the bell" }),
        };
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return customer.Client.SendAsync(request);
    }

    private async Task<JsonElement> BookOneAsync(Customer customer, World world, int hour, int vehicle = 0)
    {
        var response = await BookAsync(customer, null, Item(customer.VehicleIds[vehicle], world.PackageId, At(hour)));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.StatusCode == HttpStatusCode.Created, body.ToString());
        return body.GetProperty("bookings")[0];
    }

    private async Task<int[]> SlotHoursAsync(World world)
    {
        var d = _date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var lat = world.Lat.ToString(CultureInfo.InvariantCulture);
        var lng = world.Lng.ToString(CultureInfo.InvariantCulture);
        var body = await _guest.GetFromJsonAsync<JsonElement>(
            $"/api/v1/availability?date={d}&latitude={lat}&longitude={lng}&vehicleCategoryId={world.VehicleCategoryId}&packageId={world.PackageId}");
        return body.GetProperty("slots").EnumerateArray().Select(s => s.GetProperty("startsAt").GetDateTimeOffset().Hour).ToArray();
    }

    private async Task<JsonElement> AdminBookingAsync(Guid id) =>
        await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/bookings/{id}");

    private static Guid AssignedEmployee(JsonElement adminBooking) => adminBooking.GetProperty("employee").GetProperty("id").GetGuid();

    // ---------- booking ----------

    [Fact]
    public async Task Customer_books_a_slot_with_snapshots_and_history()
    {
        var world = await CreateWorldAsync();
        var employee = await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);

        var response = await BookAsync(customer, null, Item(customer.VehicleIds[0], world.PackageId, At(11), world.ExtraId));
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = Assert.Single(created.GetProperty("bookings").EnumerateArray());

        Assert.Equal("Confirmed", booking.GetProperty("status").GetString());
        Assert.Equal("Unpaid", booking.GetProperty("paymentStatus").GetString());
        Assert.Equal(8.75m, booking.GetProperty("totalPrice").GetDecimal());
        Assert.Equal(45, booking.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(At(11), booking.GetProperty("startsAt").GetDateTimeOffset());
        Assert.Equal(At(11, 45), booking.GetProperty("endsAt").GetDateTimeOffset());
        Assert.Equal(2, booking.GetProperty("lines").GetArrayLength());
        Assert.Equal("Home", booking.GetProperty("location").GetProperty("label").GetString());
        Assert.Equal(8, booking.GetProperty("reference").GetString()!.Length);
        Assert.True(booking.GetProperty("canChange").GetBoolean());
        Assert.Equal(At(9), booking.GetProperty("changeDeadline").GetDateTimeOffset());

        // The slot is gone for everyone else (single employee).
        Assert.Equal(new[] { 10, 12, 13 }, await SlotHoursAsync(world));

        var upcoming = await customer.Client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/bookings");
        Assert.Contains(upcoming!, b => b.Id() == booking.Id());

        var admin = await AdminBookingAsync(booking.Id());
        Assert.Equal(employee, AssignedEmployee(admin));
        Assert.Equal("Confirmed", admin.GetProperty("statusHistory")[0].GetProperty("to").GetString());
        Assert.Equal("Customer", admin.GetProperty("statusHistory")[0].GetProperty("actorRole").GetString());
        Assert.Equal("Assigned", admin.GetProperty("assignmentHistory")[0].GetProperty("kind").GetString());

        // Later price changes do not rewrite the booking.
        var package = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/catalog/packages/{world.PackageId}");
        var update = JsonSerializer.Deserialize<Dictionary<string, object>>(package.GetRawText())!;
        update["prices"] = new[] { new { vehicleCategoryId = world.VehicleCategoryId, price = 20m, durationMinutes = 90 } };
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync($"/api/v1/admin/catalog/packages/{world.PackageId}", update)).StatusCode);
        var after = await customer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/me/bookings/{booking.Id()}");
        Assert.Equal(8.75m, after.GetProperty("totalPrice").GetDecimal());
    }

    [Fact]
    public async Task Booking_validates_vehicle_location_and_slot()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);
        var other = await CreateCustomerAsync(world);

        var foreignVehicle = await BookAsync(customer, null, Item(other.VehicleIds[0], world.PackageId, At(11)));
        Assert.Equal("bookings.vehicle_not_found", await foreignVehicle.ErrorCodeAsync());

        var offGrid = await BookAsync(customer, null, Item(customer.VehicleIds[0], world.PackageId, At(11, 30)));
        Assert.Equal(HttpStatusCode.Conflict, offGrid.StatusCode);
        Assert.Equal("bookings.slot_unavailable", await offGrid.ErrorCodeAsync());

        var noStaff = await BookAsync(customer, null, Item(customer.VehicleIds[0], world.PackageId, At(16)));
        Assert.Equal("bookings.slot_unavailable", await noStaff.ErrorCodeAsync());

        var outside = await customer.Client.PostAsJsonAsync("/api/v1/bookings", new
        {
            location = new { latitude = world.Lat + 0.01, longitude = world.Lng },
            items = new[] { Item(customer.VehicleIds[0], world.PackageId, At(11)) },
        });
        Assert.Equal("bookings.location_not_covered", await outside.ErrorCodeAsync());

        // A map pin inside the area works without a saved address.
        var pinned = await customer.Client.PostAsJsonAsync("/api/v1/bookings", new
        {
            location = new { latitude = world.Lat, longitude = world.Lng, notes = "Blue gate" },
            items = new[] { Item(customer.VehicleIds[0], world.PackageId, At(11)) },
        });
        Assert.Equal(HttpStatusCode.Created, pinned.StatusCode);
        var booking = (await pinned.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bookings")[0];
        Assert.Equal("Blue gate", booking.GetProperty("location").GetProperty("notes").GetString());

        // Customers cannot see each other's bookings.
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"/api/v1/me/bookings/{booking.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _guest.PostAsJsonAsync("/api/v1/bookings", new { })).StatusCode);
    }

    [Fact]
    public async Task Concurrent_bookings_for_one_employee_slot_confirm_exactly_one()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world, vehicles: 5);

        var responses = await Task.WhenAll(customer.VehicleIds.Select(v => BookAsync(customer, null, Item(v, world.PackageId, At(12)))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var failed in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
            Assert.Equal("bookings.slot_unavailable", await failed.ErrorCodeAsync());
        }
    }

    [Fact]
    public async Task Multi_vehicle_booking_is_all_or_nothing()
    {
        var world = await CreateWorldAsync();
        var first = await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world, vehicles: 2);
        var items = customer.VehicleIds.Select(v => Item(v, world.PackageId, At(11))).ToArray();

        // One employee cannot wash two cars at 11:00: nothing is booked.
        var rejected = await BookAsync(customer, null, items);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Equal("bookings.item_unavailable", await rejected.ErrorCodeAsync());
        Assert.Empty((await customer.Client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/bookings"))!);
        Assert.Equal(new[] { 10, 11, 12, 13 }, await SlotHoursAsync(world));

        // With a second employee both cars are booked together, one employee each.
        var second = await EmployeeOnShiftAsync(10, 14);
        var accepted = await BookAsync(customer, null, items);
        var body = await accepted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        var bookings = body.GetProperty("bookings").EnumerateArray().ToList();
        Assert.Equal(2, bookings.Count);
        Assert.All(bookings, b => Assert.Equal(body.GetProperty("groupId").GetGuid(), b.GetProperty("groupId").GetGuid()));
        var employees = new List<Guid>();
        foreach (var b in bookings)
        {
            employees.Add(AssignedEmployee(await AdminBookingAsync(b.Id())));
        }

        Assert.Equal(new[] { first, second }.Order(), employees.Order());
    }

    [Fact]
    public async Task Idempotency_key_makes_retries_safe()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 18);
        var customer = await CreateCustomerAsync(world);
        var key = Guid.NewGuid().ToString();

        var first = await BookAsync(customer, key, Item(customer.VehicleIds[0], world.PackageId, At(11)));
        var retry = await BookAsync(customer, key, Item(customer.VehicleIds[0], world.PackageId, At(11)));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var a = await first.Content.ReadFromJsonAsync<JsonElement>();
        var b = await retry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(a.GetProperty("groupId").GetGuid(), b.GetProperty("groupId").GetGuid());
        Assert.Single((await customer.Client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/bookings"))!);
    }

    // ---------- cancel / reschedule ----------

    [Fact]
    public async Task Customer_cancels_before_the_cutoff_but_not_after()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 18);
        var customer = await CreateCustomerAsync(world);
        var early = await BookOneAsync(customer, world, 11);
        var late = await BookOneAsync(customer, world, 15);

        var cancelled = await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{early.Id()}/cancel", new { reason = "Plans changed" });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var body = await cancelled.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.False(body.GetProperty("canChange").GetBoolean());
        Assert.Contains(11, await SlotHoursAsync(world));

        // 13:30 is less than 2 hours before 15:00.
        _clock.SetUtcNow(At(13, 30).ToUniversalTime());
        var tooLate = await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{late.Id()}/cancel", new { });
        Assert.Equal(HttpStatusCode.Conflict, tooLate.StatusCode);
        Assert.Equal("bookings.change_window_closed", await tooLate.ErrorCodeAsync());
        var detail = await customer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/me/bookings/{late.Id()}");
        Assert.False(detail.GetProperty("canChange").GetBoolean());

        // Admins are not bound by the cutoff.
        var byAdmin = await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{late.Id()}/cancel", new { reason = "Customer called" });
        Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);
        var history = (await byAdmin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statusHistory");
        Assert.Equal("Admin", history[history.GetArrayLength() - 1].GetProperty("actorRole").GetString());

        var again = await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{late.Id()}/cancel", new { });
        Assert.Equal("bookings.not_changeable", await again.ErrorCodeAsync());
    }

    [Fact]
    public async Task Reschedule_moves_capacity_atomically()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);
        var booking = await BookOneAsync(customer, world, 11);
        await BookOneAsync(await CreateCustomerAsync(world), world, 13);

        var moved = await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking.Id()}/reschedule", new { startsAt = At(12) });
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(At(12), (await moved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("startsAt").GetDateTimeOffset());
        Assert.Equal(new[] { 10, 11 }, await SlotHoursAsync(world));

        // 13:00 is taken: the booking stays at 12:00.
        var taken = await customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{booking.Id()}/reschedule", new { startsAt = At(13) });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("bookings.slot_unavailable", await taken.ErrorCodeAsync());
        var detail = await AdminBookingAsync(booking.Id());
        Assert.Equal(At(12), detail.GetProperty("booking").GetProperty("startsAt").GetDateTimeOffset());
        Assert.Equal(new[] { 10, 11 }, await SlotHoursAsync(world));
        var rescheduled = detail.GetProperty("assignmentHistory").EnumerateArray().Last();
        Assert.Equal("Rescheduled", rescheduled.GetProperty("kind").GetString());
        Assert.Equal(At(11), rescheduled.GetProperty("fromStartsAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Concurrent_reschedules_to_one_slot_move_only_one_booking()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 16);
        var customer = await CreateCustomerAsync(world, vehicles: 2);
        var a = await BookOneAsync(customer, world, 10, vehicle: 0);
        var b = await BookOneAsync(customer, world, 12, vehicle: 1);

        var responses = await Task.WhenAll(
            customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{a.Id()}/reschedule", new { startsAt = At(14) }),
            customer.Client.PostAsJsonAsync($"/api/v1/me/bookings/{b.Id()}/reschedule", new { startsAt = At(14) }));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var starts = new List<int>();
        foreach (var id in new[] { a.Id(), b.Id() })
        {
            starts.Add((await AdminBookingAsync(id)).GetProperty("booking").GetProperty("startsAt").GetDateTimeOffset().Hour);
        }

        Assert.Contains(14, starts);
        Assert.True(starts.Contains(10) || starts.Contains(12));
    }

    // ---------- roster changes and admin assignment ----------

    [Fact]
    public async Task Unavailability_reassigns_or_flags_and_admin_resolves()
    {
        var world = await CreateWorldAsync();
        var first = await EmployeeOnShiftAsync(10, 14);
        var second = await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);
        var booking = await BookOneAsync(customer, world, 11);
        var assigned = AssignedEmployee(await AdminBookingAsync(booking.Id()));
        var other = assigned == first ? second : first;

        // The assigned employee becomes unavailable: the job moves to the other one.
        var unavailable = await _admin.CreateAsync(
            $"/api/v1/admin/employees/{assigned}/unavailability", new { startsAt = At(10), endsAt = At(14), reason = "Sick" });
        Assert.Equal(1, unavailable.GetProperty("affectedReservations").GetInt32());
        Assert.Equal(1, unavailable.GetProperty("reassigned").GetInt32());
        var detail = await AdminBookingAsync(booking.Id());
        Assert.Equal(other, AssignedEmployee(detail));
        var change = detail.GetProperty("assignmentHistory").EnumerateArray().Last();
        Assert.Equal("Reassigned", change.GetProperty("kind").GetString());
        Assert.Equal("System", change.GetProperty("actorRole").GetString());
        Assert.Equal("employee_unavailable", change.GetProperty("reason").GetString());

        // Now the other employee's shift is cancelled too: nobody can take it, so it is flagged.
        var shifts = await _admin.GetFromJsonAsync<JsonElement[]>($"/api/v1/admin/employees/{other}/shifts");
        var cancel = await _admin.DeleteAsync($"/api/v1/admin/employees/{other}/shifts/{shifts![0].Id()}");
        var impact = await cancel.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, impact.GetProperty("needsAttention").GetInt32());
        detail = await AdminBookingAsync(booking.Id());
        Assert.True(detail.GetProperty("needsAttention").GetBoolean());
        Assert.Equal("shift_cancelled", detail.GetProperty("attentionReason").GetString());

        var flagged = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/bookings?needsAttention=true&from={Iso(_date)}&to={Iso(_date)}");
        Assert.Contains(flagged.GetProperty("items").EnumerateArray(), b => b.Id() == booking.Id());

        // Automatic assignment finds nobody; once the first employee is available again the admin assigns them.
        var auto = await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking.Id()}/assign", new { employeeId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Conflict, auto.StatusCode);
        var periodId = unavailable.GetProperty("unavailability").Id();
        await _admin.DeleteAsync($"/api/v1/admin/employees/{assigned}/unavailability/{periodId}");
        var manual = await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking.Id()}/assign", new { employeeId = assigned, reason = "Back at work" });
        var resolved = await manual.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, manual.StatusCode);
        Assert.False(resolved.GetProperty("needsAttention").GetBoolean());
        Assert.Equal(assigned, AssignedEmployee(resolved));
    }

    [Fact]
    public async Task Deactivating_an_employee_reassigns_their_jobs()
    {
        var world = await CreateWorldAsync();
        var first = await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);
        var booking = await BookOneAsync(customer, world, 12);
        var second = await EmployeeOnShiftAsync(10, 14);

        var response = await _admin.PutAsJsonAsync($"/api/v1/admin/employees/{first}", new { employeeCode = "X-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(), fullName = "Leaving", isActive = false });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("reassigned").GetInt32());
        Assert.Equal(second, AssignedEmployee(await AdminBookingAsync(booking.Id())));
    }

    [Fact]
    public async Task Admin_assigns_only_employees_who_can_take_the_job()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 14);
        var lateShift = await EmployeeOnShiftAsync(15, 20);
        var customer = await CreateCustomerAsync(world);
        var booking = await BookOneAsync(customer, world, 11);

        var refused = await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking.Id()}/assign", new { employeeId = lateShift });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("bookings.employee_cannot_take", await refused.ErrorCodeAsync());

        // Admins may move a job outside the fixed start times, onto the late shift.
        var moved = await _admin.PostAsJsonAsync($"/api/v1/admin/bookings/{booking.Id()}/reschedule", new { startsAt = At(15, 30), reason = "Customer request" });
        var body = await moved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(lateShift, AssignedEmployee(body));
        Assert.Equal(At(15, 30), body.GetProperty("booking").GetProperty("startsAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Admin_books_for_a_customer_and_finds_it()
    {
        var world = await CreateWorldAsync();
        await EmployeeOnShiftAsync(10, 14);
        var customer = await CreateCustomerAsync(world);

        var created = await _admin.PostAsJsonAsync("/api/v1/admin/bookings", new
        {
            customerId = customer.Id,
            location = new { addressId = customer.AddressId },
            items = new[] { Item(customer.VehicleIds[0], world.PackageId, At(12)) },
        });
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(created.StatusCode == HttpStatusCode.Created, body.ToString());
        var booking = body.GetProperty("bookings")[0];
        var reference = booking.GetProperty("booking").GetProperty("reference").GetString()!;
        var plate = booking.GetProperty("booking").GetProperty("vehicle").GetProperty("plateNumber").GetString()!;

        Assert.Single((await customer.Client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/bookings"))!);

        var byReference = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/bookings?search={reference.ToLowerInvariant()}");
        Assert.Equal(reference, Assert.Single(byReference.GetProperty("items").EnumerateArray()).GetProperty("reference").GetString());

        var d = _date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var byPlate = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/bookings?search={plate}&from={d}&to={d}");
        Assert.Contains(byPlate.GetProperty("items").EnumerateArray(), b => b.GetProperty("reference").GetString() == reference);

        var summary = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/bookings/summary?date={d}");
        Assert.True(summary.GetProperty("total").GetInt32() >= 1);
        Assert.True(summary.GetProperty("byStatus").GetProperty("Confirmed").GetInt32() >= 1);

        // Customer lookup: by name only returns name matches; by mobile digits finds the number.
        var name = "Rana " + new string(Guid.NewGuid().ToString("N").Select(c => (char)('a' + (c % 26))).ToArray());
        Assert.True((await customer.Client.PatchAsJsonAsync("/api/v1/me", new { fullName = name })).IsSuccessStatusCode);
        var byName = await _admin.GetFromJsonAsync<JsonElement[]>($"/api/v1/admin/customers?search={Uri.EscapeDataString(name)}");
        Assert.Equal(customer.Id, Assert.Single(byName!).Id());
        var mobile = (await customer.Client.GetFromJsonAsync<JsonElement>("/api/v1/me")).GetProperty("mobile").GetString()!;
        var byMobile = await _admin.GetFromJsonAsync<JsonElement[]>($"/api/v1/admin/customers?search=0{mobile[4..]}");
        Assert.Contains(byMobile!, c => c.Id() == customer.Id);
        var detail = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/customers/{customer.Id}");
        Assert.Single(detail.GetProperty("vehicles").EnumerateArray());
        Assert.Single(detail.GetProperty("addresses").EnumerateArray());
    }
}
