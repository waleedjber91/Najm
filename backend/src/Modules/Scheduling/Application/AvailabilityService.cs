using Najm.BuildingBlocks.Domain;
using Najm.Modules.Catalog.Contracts;
using Najm.Modules.Coverage.Contracts;
using Najm.Modules.Scheduling.Domain;

namespace Najm.Modules.Scheduling.Application;

public sealed record AvailabilityQuery(
    DateOnly Date,
    double Latitude,
    double Longitude,
    Guid VehicleCategoryId,
    Guid PackageId,
    IReadOnlyCollection<Guid> ExtraIds);

public sealed record AvailabilityResult(
    DateOnly Date,
    ServiceAreaMatch ServiceArea,
    ServiceQuote Quote,
    IReadOnlyList<TimeRange> Slots);

/// <summary>
/// Server-side slot calculation. A slot is returned only if at least one employee could take the job right now;
/// results are advisory until a reservation succeeds.
/// </summary>
public sealed class AvailabilityService(
    ICoverageService coverage,
    IServiceQuoter quoter,
    SchedulingSettingsService settingsService,
    PlanningService planning,
    TimeProvider clock)
{
    public async Task<Result<AvailabilityResult>> GetSlotsAsync(AvailabilityQuery query, CancellationToken ct)
    {
        if (!IsValidLocation(query.Latitude, query.Longitude))
        {
            return SchedulingErrors.LocationInvalid;
        }

        var area = await coverage.FindAreaAsync(query.Latitude, query.Longitude, ct);
        if (area is null)
        {
            return SchedulingErrors.LocationNotCovered;
        }

        var quote = await quoter.QuoteAsync(query.VehicleCategoryId, query.PackageId, query.ExtraIds, ct);
        if (!quote.IsSuccess)
        {
            return quote.Error;
        }

        var settings = await settingsService.GetAsync(ct);
        var now = clock.GetUtcNow();
        if (!planning.IsWithinHorizon(query.Date, settings, now))
        {
            return SchedulingErrors.DateOutOfRange;
        }

        var day = await planning.LoadDayAsync(query.Date, settings, ct);
        var location = new GeoLocation(query.Latitude, query.Longitude);
        var slots = planning.CandidateJobs(day, settings, quote.Value.TotalDurationMinutes, now)
            .Where(job => SlotPlanner.ChooseEmployee(day.Employees, job, location, settings.Travel, day.LocalDay) is not null)
            .ToList();

        return new AvailabilityResult(query.Date, area, quote.Value, slots);
    }

    public static bool IsValidLocation(double latitude, double longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;
}
