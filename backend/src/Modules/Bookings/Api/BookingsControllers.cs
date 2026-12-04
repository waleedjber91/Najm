using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Bookings.Application;
using Najm.Modules.Bookings.Domain;

namespace Najm.Modules.Bookings.Api;

/// <summary>
/// Customer bookings. Booking is confirmed immediately when every vehicle gets an employee; otherwise nothing is
/// booked (<c>409</c>). Send an <c>Idempotency-Key</c> header (e.g. a UUID per checkout) so retries never book twice.
/// </summary>
[Route("api/v1")]
[Authorize(Policy = Policies.Customer)]
[Tags("Bookings")]
public sealed class CustomerBookingsController(
    BookingService bookings,
    BookingQueries queries,
    BookingMapper mapper,
    ICurrentUser currentUser,
    TimeProvider clock) : ApiControllerBase
{
    private Guid CustomerId => currentUser.RequiredUserId;

    [HttpPost("bookings")]
    [ProducesResponseType<CreateBookingResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<CreateBookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        CreateBookingBody body, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var result = await bookings.CreateAsync(
            new CreateBookingsCommand(
                CustomerId, ToLocation(body.Location), ToItems(body.Items), body.Notes, idempotencyKey, BookingActor.Customer(CustomerId)),
            ct);
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var cutoff = await bookings.CustomerCutoffAsync(ct);
        var now = clock.GetUtcNow();
        var response = new CreateBookingResponse(result.Value.GroupId, result.Value.Bookings.Select(b => mapper.ToResponse(b, cutoff, now)).ToList());
        return result.Value.Replayed ? Ok(response) : StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary><c>scope=upcoming</c> (default, soonest first) or <c>past</c> (incl. cancelled; newest first).</summary>
    [HttpGet("me/bookings")]
    public async Task<IEnumerable<BookingResponse>> List(BookingScope scope = BookingScope.Upcoming, CancellationToken ct = default)
    {
        var cutoff = await bookings.CustomerCutoffAsync(ct);
        var now = clock.GetUtcNow();
        return (await queries.ListForCustomerAsync(CustomerId, scope, ct)).Select(b => mapper.ToResponse(b, cutoff, now));
    }

    [HttpGet("me/bookings/{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var booking = await queries.GetAsync(id, CustomerId, ct);
        return booking is null ? Failure(BookingErrors.NotFound) : Ok(await RespondAsync(booking, ct));
    }

    /// <summary>Allowed until the cutoff (default 2 hours before); later, <c>409 bookings.change_window_closed</c>.</summary>
    [HttpPost("me/bookings/{id:guid}/cancel")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancelBody? body, CancellationToken ct) =>
        await RespondAsync(await bookings.CancelAsync(id, CustomerId, ChangeMode.Customer, BookingActor.Customer(CustomerId), body?.Reason, ct), ct);

    /// <summary>Pick a new slot from <c>GET /availability</c>. The old slot is kept if the new one is not available.</summary>
    [HttpPost("me/bookings/{id:guid}/reschedule")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reschedule(Guid id, RescheduleBody body, CancellationToken ct) =>
        await RespondAsync(
            await bookings.RescheduleAsync(id, CustomerId, ChangeMode.Customer, body.StartsAt, BookingActor.Customer(CustomerId), body.Reason, ct),
            ct);

    /// <summary>Before/after photos taken by the employee (links expire; fetch again for fresh ones).</summary>
    [HttpGet("me/bookings/{id:guid}/photos")]
    [ProducesResponseType<IEnumerable<PhotoResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Photos(Guid id, CancellationToken ct)
    {
        var booking = await queries.GetAsync(id, CustomerId, ct);
        return booking is null
            ? Failure(BookingErrors.NotFound)
            : Ok((await queries.PhotosAsync(id, ct)).Select(p => mapper.ToPhoto(p, booking)));
    }

    private async Task<IActionResult> RespondAsync(Result<Booking> result, CancellationToken ct) =>
        result.IsSuccess ? Ok(await RespondAsync(result.Value, ct)) : Failure(result.Error);

    private async Task<BookingResponse> RespondAsync(Booking booking, CancellationToken ct) =>
        mapper.ToResponse(booking, await bookings.CustomerCutoffAsync(ct), clock.GetUtcNow());

    internal static BookingLocationInput ToLocation(LocationBody? body) =>
        new(body?.AddressId, body?.Latitude, body?.Longitude, body?.Notes);

    internal static IReadOnlyList<BookingItemInput> ToItems(IReadOnlyList<BookingItemBody>? items) =>
        (items ?? []).Select(i => new BookingItemInput(i.VehicleId, i.PackageId, i.ExtraIds, i.StartsAt)).ToList();
}

/// <summary>
/// Admin booking operations. Admins are not bound by the customer cutoff, and may reschedule or assign outside
/// the public booking rules; employee shifts, overlaps and travel time always apply.
/// </summary>
[Route("api/v1/admin/bookings")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Bookings")]
public sealed class AdminBookingsController(
    BookingService bookings,
    JobService jobs,
    BookingQueries queries,
    BookingMapper mapper,
    BusinessTime time,
    ICurrentUser currentUser,
    TimeProvider clock) : ApiControllerBase
{
    private BookingActor Actor => BookingActor.Admin(currentUser.RequiredUserId);

    /// <param name="from">First local date (inclusive).</param>
    /// <param name="to">Last local date (inclusive).</param>
    /// <param name="search">Booking reference, plate number or customer mobile.</param>
    [HttpGet]
    public async Task<AdminBookingPage> List(
        DateOnly? from,
        DateOnly? to,
        BookingStatus? status,
        Guid? employeeId,
        Guid? customerId,
        bool? needsAttention,
        string? search,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var result = await queries.SearchAsync(
            new AdminBookingFilter(from, to, status, employeeId, customerId, needsAttention, search, page, pageSize), ct);
        return new AdminBookingPage(await mapper.ToListItemsAsync(result.Items, ct), result.Total, result.PageNumber, result.PageSize);
    }

    /// <summary>Counts for a local date (default today) and how many upcoming bookings need attention.</summary>
    [HttpGet("summary")]
    public async Task<BookingSummaryResponse> Summary(DateOnly? date, CancellationToken ct)
    {
        var summary = await queries.SummaryAsync(date ?? time.LocalDate(clock.GetUtcNow()), ct);
        return new BookingSummaryResponse(summary.Date, summary.Total, summary.ByStatus, summary.NeedsAttention);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminBookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var booking = await queries.GetAsync(id, null, ct);
        return booking is null ? Failure(BookingErrors.NotFound) : Ok(await RespondAsync(booking, ct));
    }

    /// <summary>Book on a customer's behalf (their saved vehicles/addresses). Same rules as the customer app.</summary>
    [HttpPost]
    [ProducesResponseType<AdminCreateBookingResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        AdminCreateBookingBody body, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var result = await bookings.CreateAsync(
            new CreateBookingsCommand(
                body.CustomerId,
                CustomerBookingsController.ToLocation(body.Location),
                CustomerBookingsController.ToItems(body.Items),
                body.Notes,
                idempotencyKey,
                Actor),
            ct);
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var responses = new List<AdminBookingResponse>();
        foreach (var booking in result.Value.Bookings)
        {
            responses.Add(await RespondAsync(booking, ct));
        }

        return StatusCode(result.Value.Replayed ? StatusCodes.Status200OK : StatusCodes.Status201Created, new AdminCreateBookingResponse(result.Value.GroupId, responses));
    }

    /// <summary>Assign to a specific employee, or <c>employeeId: null</c> to choose automatically. Clears "needs attention".</summary>
    [HttpPost("{id:guid}/assign")]
    [ProducesResponseType<AdminBookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Assign(Guid id, AssignBody body, CancellationToken ct) =>
        await RespondAsync(await bookings.AssignAsync(id, body.EmployeeId, Actor, body.Reason, ct), ct);

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<AdminBookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancelBody body, CancellationToken ct) =>
        await RespondAsync(await bookings.CancelAsync(id, null, ChangeMode.Admin, Actor, body.Reason, ct), ct);

    [HttpPost("{id:guid}/reschedule")]
    [ProducesResponseType<AdminBookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reschedule(Guid id, RescheduleBody body, CancellationToken ct) =>
        await RespondAsync(await bookings.RescheduleAsync(id, null, ChangeMode.Admin, body.StartsAt, Actor, body.Reason, ct), ct);

    /// <summary>
    /// Confirms the employee's arrival when GPS validation is impossible (no signal or poor accuracy).
    /// Allowed while Confirmed or On the way; the reason is required and recorded.
    /// </summary>
    [HttpPost("{id:guid}/arrival-override")]
    [ProducesResponseType<AdminBookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> OverrideArrival(Guid id, ReasonBody body, CancellationToken ct) =>
        await RespondAsync(await jobs.OverrideArrivalAsync(currentUser.RequiredUserId, id, body.Reason, ct), ct);

    private async Task<IActionResult> RespondAsync(Result<Booking> result, CancellationToken ct) =>
        result.IsSuccess ? Ok(await RespondAsync(result.Value, ct)) : Failure(result.Error);

    private async Task<AdminBookingResponse> RespondAsync(Booking booking, CancellationToken ct) =>
        await mapper.ToAdminResponseAsync(
            booking, await queries.PhotosAsync(booking.Id, ct), await bookings.CustomerCutoffAsync(ct), clock.GetUtcNow(), ct);
}

/// <summary>Rules for the employee's on-site workflow: GPS radius/accuracy, photo counts and sizes, timing.</summary>
[Route("api/v1/admin/service-settings")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Bookings")]
public sealed class AdminServiceSettingsController(ServiceSettingsService settings) : ApiControllerBase
{
    [HttpGet]
    public async Task<ServiceSettingsBody> Get(CancellationToken ct) => ToBody(await settings.GetAsync(ct));

    [HttpPut]
    [ProducesResponseType<ServiceSettingsBody>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(ServiceSettingsBody body, CancellationToken ct)
    {
        var result = await settings.UpdateAsync(
            new ServiceSettingsValues(
                body.ArrivalRadiusMeters, body.MaxGpsAccuracyMeters, body.MinBeforePhotos, body.MinAfterPhotos,
                body.MaxPhotosPerKind, body.MaxPhotoSizeMb, body.OnTheWayLeadMinutes, body.ContactVisibleBeforeMinutes),
            ct);
        return result.IsSuccess ? Ok(ToBody(result.Value)) : Failure(result.Error);
    }

    private static ServiceSettingsBody ToBody(ServiceSettings s) => new(
        s.ArrivalRadiusMeters, s.MaxGpsAccuracyMeters, s.MinBeforePhotos, s.MinAfterPhotos, s.MaxPhotosPerKind, s.MaxPhotoSizeMb,
        s.OnTheWayLeadMinutes, s.ContactVisibleBeforeMinutes);
}
