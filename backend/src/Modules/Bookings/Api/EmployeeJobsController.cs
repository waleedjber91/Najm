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

/// <summary>A photo from the in-app camera (multipart/form-data).</summary>
public sealed class PhotoForm
{
    public IFormFile? File { get; set; }

    public PhotoKind Kind { get; set; }

    /// <summary>When the camera took the photo (device time, with offset).</summary>
    public DateTimeOffset? CapturedAt { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public double? AccuracyMeters { get; set; }
}

/// <summary>
/// The Employee app's jobs. Only the signed-in employee's assigned bookings are visible. The visit goes
/// <c>on-the-way</c> → <c>arrive</c> (GPS within the radius) → before photos → <c>start</c> → after photos →
/// <c>complete</c>. Cash is recorded with <c>POST /employee/bookings/{id}/cash-payment</c> at any point of the visit.
/// </summary>
[Route("api/v1/employee/bookings")]
[Authorize(Policy = Policies.Employee)]
[Tags("Employee: Jobs")]
public sealed class EmployeeJobsController(
    JobService jobs,
    BookingService bookings,
    BookingQueries queries,
    BookingMapper mapper,
    ServiceSettingsService settings,
    BusinessTime time,
    ICurrentUser currentUser,
    TimeProvider clock) : ApiControllerBase
{
    private Guid UserId => currentUser.RequiredUserId;

    /// <summary>Jobs for a local date (default today), soonest first; a job still in progress from earlier is included.</summary>
    [HttpGet]
    [ProducesResponseType<IEnumerable<EmployeeJobListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(DateOnly? date, CancellationToken ct)
    {
        var employee = await jobs.ResolveEmployeeAsync(UserId, ct);
        if (!employee.IsSuccess)
        {
            return Failure(employee.Error);
        }

        var list = await queries.ListForEmployeeAsync(employee.Value.Id, date ?? time.LocalDate(clock.GetUtcNow()), ct);
        return Ok(list.Select(mapper.ToEmployeeListItem));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var employee = await jobs.ResolveEmployeeAsync(UserId, ct);
        if (!employee.IsSuccess)
        {
            return Failure(employee.Error);
        }

        var booking = await queries.GetForEmployeeAsync(employee.Value.Id, id, ct);
        return booking is null ? Failure(BookingErrors.NotFound) : Ok(await RespondAsync(booking, ct));
    }

    /// <summary>Allowed from the configured lead time before the start, one active job at a time.</summary>
    [HttpPost("{id:guid}/on-the-way")]
    [ProducesResponseType<EmployeeJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> OnTheWay(Guid id, CancellationToken ct) =>
        await RespondAsync(await jobs.StartTripAsync(UserId, id, ct), ct);

    /// <summary>
    /// Send the phone's current position. Rejected with <c>bookings.gps_inaccurate</c> or <c>bookings.too_far</c>
    /// (retry, or operations can confirm the arrival).
    /// </summary>
    [HttpPost("{id:guid}/arrive")]
    [ProducesResponseType<EmployeeJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Arrive(Guid id, GpsBody body, CancellationToken ct) =>
        await RespondAsync(await jobs.ArriveAsync(UserId, id, new GpsFix(body.Latitude, body.Longitude, body.AccuracyMeters), ct), ct);

    /// <summary>Needs the minimum number of before photos.</summary>
    [HttpPost("{id:guid}/start")]
    [ProducesResponseType<EmployeeJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct) =>
        await RespondAsync(await jobs.StartServiceAsync(UserId, id, ct), ct);

    /// <summary>Needs the minimum number of after photos.</summary>
    [HttpPost("{id:guid}/complete")]
    [ProducesResponseType<EmployeeJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Complete(Guid id, CancellationToken ct) =>
        await RespondAsync(await jobs.CompleteAsync(UserId, id, ct), ct);

    /// <summary>On site but the customer or vehicle could not be reached (reason required).</summary>
    [HttpPost("{id:guid}/customer-unavailable")]
    [ProducesResponseType<EmployeeJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CustomerUnavailable(Guid id, ReasonBody body, CancellationToken ct) =>
        await RespondAsync(await jobs.CustomerUnavailableAsync(UserId, id, body.Reason, ct), ct);

    /// <summary>
    /// Upload a before/after photo taken with the in-app camera (JPEG, PNG, HEIC or WebP; size limit in service settings).
    /// Before photos: after arriving, until the service starts. After photos: while the service is in progress.
    /// </summary>
    [HttpPost("{id:guid}/photos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(30 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 30 * 1024 * 1024)]
    [ProducesResponseType<PhotoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddPhoto(Guid id, [FromForm] PhotoForm form, CancellationToken ct)
    {
        if (form.File is null || form.File.Length == 0)
        {
            return Failure(JobErrors.PhotoInvalid);
        }

        await using var content = form.File.OpenReadStream();
        var result = await jobs.AddPhotoAsync(
            UserId,
            id,
            new PhotoUpload(form.Kind, content, form.CapturedAt, new GpsFix(form.Latitude, form.Longitude, form.AccuracyMeters)),
            ct);
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var booking = (await queries.GetAsync(id, null, ct))!;
        return StatusCode(StatusCodes.Status201Created, mapper.ToPhoto(result.Value, booking));
    }

    /// <summary>Remove a mistaken photo while its stage is still open.</summary>
    [HttpDelete("{id:guid}/photos/{photoId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeletePhoto(Guid id, Guid photoId, CancellationToken ct)
    {
        var result = await jobs.DeletePhotoAsync(UserId, id, photoId, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    private async Task<IActionResult> RespondAsync(Result<Booking> result, CancellationToken ct) =>
        result.IsSuccess ? Ok(await RespondAsync(result.Value, ct)) : Failure(result.Error);

    private async Task<EmployeeJobResponse> RespondAsync(Booking booking, CancellationToken ct) =>
        await mapper.ToEmployeeJobAsync(
            booking,
            await queries.PhotosAsync(booking.Id, ct),
            await settings.GetAsync(ct),
            await bookings.CustomerCutoffAsync(ct),
            clock.GetUtcNow(),
            ct);
}
