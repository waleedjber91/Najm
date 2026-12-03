using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Scheduling.Application;
using Najm.Modules.Scheduling.Domain;

namespace Najm.Modules.Scheduling.Api;

public sealed record SlotResponse(DateTimeOffset StartsAt, DateTimeOffset EndsAt);

public sealed record AvailabilityResponse(
    DateOnly Date,
    string TimeZone,
    Guid ServiceAreaId,
    int DurationMinutes,
    decimal TotalPrice,
    IReadOnlyList<SlotResponse> Slots);

public sealed record DayHoursBody(DayOfWeek Day, bool IsOpen, string? OpensAt, string? ClosesAt);

public sealed record SchedulingSettingsBody(
    IReadOnlyList<DayHoursBody> WeeklyHours,
    int SlotIntervalMinutes,
    int MinimumLeadTimeMinutes,
    int BookingHorizonDays,
    int BufferMinutes,
    double AverageSpeedKmh,
    double RoadDistanceFactor,
    int MinimumTravelMinutes,
    int MaximumTravelMinutes,
    int CustomerChangeCutoffMinutes = 120);

public sealed record ClosureBody(DateOnly StartDate, DateOnly EndDate, string? Reason);

public sealed record ClosureResponse(Guid Id, DateOnly StartDate, DateOnly EndDate, string Reason);

/// <summary>
/// Bookable appointment times. Guests may call it. Only slots the system can currently staff are returned;
/// the booking request revalidates them.
/// </summary>
[Route("api/v1/availability")]
[AllowAnonymous]
[Tags("Availability")]
public sealed class AvailabilityController(AvailabilityService availability, BusinessTime time) : ApiControllerBase
{
    /// <param name="date">Local business date, e.g. 2026-12-05.</param>
    /// <param name="extraIds">Repeat for several extras: <c>extraIds=…&amp;extraIds=…</c>.</param>
    [HttpGet]
    [ProducesResponseType<AvailabilityResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get(
        [BindRequired] DateOnly date,
        [BindRequired] double latitude,
        [BindRequired] double longitude,
        [BindRequired] Guid vehicleCategoryId,
        [BindRequired] Guid packageId,
        [FromQuery] Guid[]? extraIds,
        CancellationToken ct)
    {
        var result = await availability.GetSlotsAsync(
            new AvailabilityQuery(date, latitude, longitude, vehicleCategoryId, packageId, extraIds ?? []), ct);
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var value = result.Value;
        return Ok(new AvailabilityResponse(
            value.Date,
            time.ZoneId,
            value.ServiceArea.ServiceAreaId,
            value.Quote.TotalDurationMinutes,
            value.Quote.TotalPrice,
            value.Slots.Select(s => new SlotResponse(time.ToLocal(s.Start), time.ToLocal(s.End))).ToList()));
    }
}

/// <summary>Operating hours (local "HH:mm"), slot rules and travel assumptions; same for all service areas.</summary>
[Route("api/v1/admin/scheduling")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Scheduling")]
public sealed class AdminSchedulingController(SchedulingSettingsService settings) : ApiControllerBase
{
    [HttpGet("settings")]
    public async Task<SchedulingSettingsBody> GetSettings(CancellationToken ct) => ToBody(await settings.GetAsync(ct));

    [HttpPut("settings")]
    [ProducesResponseType<SchedulingSettingsBody>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(SchedulingSettingsBody body, CancellationToken ct)
    {
        var hours = new List<DayHours>();
        foreach (var day in body.WeeklyHours ?? [])
        {
            if (!TryParseTime(day.OpensAt, out var opens) || !TryParseTime(day.ClosesAt, out var closes))
            {
                return Failure(SchedulingErrors.SettingsInvalid);
            }

            hours.Add(new DayHours(day.Day, day.IsOpen, opens, closes));
        }

        var values = new SchedulingSettingsValues(
            hours,
            body.SlotIntervalMinutes,
            body.MinimumLeadTimeMinutes,
            body.BookingHorizonDays,
            new TravelRules(body.BufferMinutes, body.AverageSpeedKmh, body.RoadDistanceFactor, body.MinimumTravelMinutes, body.MaximumTravelMinutes),
            body.CustomerChangeCutoffMinutes);
        var result = await settings.UpdateAsync(values, ct);
        return result.IsSuccess ? Ok(ToBody(result.Value)) : Failure(result.Error);
    }

    [HttpGet("closures")]
    public async Task<IEnumerable<ClosureResponse>> ListClosures(CancellationToken ct) =>
        (await settings.ListClosuresAsync(ct)).Select(c => new ClosureResponse(c.Id, c.StartDate, c.EndDate, c.Reason));

    /// <summary>Whole-day closure (holiday, exceptional closure); dates are inclusive.</summary>
    [HttpPost("closures")]
    [ProducesResponseType<ClosureResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateClosure(ClosureBody body, CancellationToken ct)
    {
        var result = await settings.CreateClosureAsync(body.StartDate, body.EndDate, body.Reason, ct);
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var c = result.Value;
        return Created($"/api/v1/admin/scheduling/closures/{c.Id}", new ClosureResponse(c.Id, c.StartDate, c.EndDate, c.Reason));
    }

    [HttpDelete("closures/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteClosure(Guid id, CancellationToken ct)
    {
        var result = await settings.DeleteClosureAsync(id, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    private static SchedulingSettingsBody ToBody(SchedulingSettings s) => new(
        s.WeeklyHours.Select(h => new DayHoursBody(h.Day, h.IsOpen, Format(h.OpensAt), Format(h.ClosesAt))).ToList(),
        s.SlotIntervalMinutes,
        s.MinimumLeadTimeMinutes,
        s.BookingHorizonDays,
        s.BufferMinutes,
        s.AverageSpeedKmh,
        s.RoadDistanceFactor,
        s.MinimumTravelMinutes,
        s.MaximumTravelMinutes,
        s.CustomerChangeCutoffMinutes);

    private static string Format(TimeOnly value) => value.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static bool TryParseTime(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
}
