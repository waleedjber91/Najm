using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Coverage.Contracts;
using Najm.Modules.Scheduling.Contracts;
using Najm.Modules.Scheduling.Domain;
using Npgsql;

namespace Najm.Modules.Scheduling.Application;

/// <summary>
/// Reserves capacity under one PostgreSQL transaction-scoped advisory lock, so concurrent reservations are
/// evaluated one at a time against fresh data (no double booking, no deadlocks). Booking volume for a single
/// operator is low enough that serializing writes is not a bottleneck; reads (availability) never take the lock.
/// An exclusion constraint on the table is a second safety net against overlapping jobs.
/// </summary>
public sealed class Scheduler(
    NajmDbContext db,
    ICoverageService coverage,
    SchedulingSettingsService settingsService,
    PlanningService planning,
    BusinessTime time,
    TimeProvider clock) : IScheduler, ISchedulingPolicy
{
    private const long ReservationLockKey = 0x4E414A4D; // "NAJM"

    public async Task<Result<Reservation>> ReserveAsync(ReservationRequest request, CancellationToken ct)
    {
        if (request.DurationMinutes is < 1 or > 600)
        {
            return SchedulingErrors.DurationInvalid;
        }

        if (!AvailabilityService.IsValidLocation(request.Latitude, request.Longitude))
        {
            return SchedulingErrors.LocationInvalid;
        }

        if (await coverage.FindAreaAsync(request.Latitude, request.Longitude, ct) is null)
        {
            return SchedulingErrors.LocationNotCovered;
        }

        IDbContextTransaction? ownTransaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct)
            : null;
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", [ReservationLockKey], ct);

            var result = await ReserveLockedAsync(request, ct);
            if (result.IsSuccess && ownTransaction is not null)
            {
                await ownTransaction.CommitAsync(ct);
            }

            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            return SchedulingErrors.SlotUnavailable;
        }
        finally
        {
            if (ownTransaction is not null)
            {
                await ownTransaction.DisposeAsync();
            }
        }
    }

    public async Task ReleaseAsync(Guid reservationId, CancellationToken ct)
    {
        var reservation = await db.Set<EmployeeReservation>().SingleOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is { ReleasedAt: null })
        {
            reservation.Release(clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task AcquireLockAsync(CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The reservation lock must be taken inside a transaction.");
        }

        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", [ReservationLockKey], ct);
    }

    public async Task<TimeSpan> CustomerChangeCutoffAsync(CancellationToken ct) =>
        TimeSpan.FromMinutes((await settingsService.GetAsync(ct)).CustomerChangeCutoffMinutes);

    private async Task<Result<Reservation>> ReserveLockedAsync(ReservationRequest request, CancellationToken ct)
    {
        var settings = await settingsService.GetAsync(ct);
        var now = clock.GetUtcNow();
        var start = request.StartsAt.ToUniversalTime();
        var job = new TimeRange(start, start.AddMinutes(request.DurationMinutes));
        var date = time.LocalDate(start);
        var day = await planning.LoadDayAsync(date, settings, ct);

        if (!request.BypassBookingWindow)
        {
            if (!planning.IsWithinHorizon(date, settings, now))
            {
                return SchedulingErrors.DateOutOfRange;
            }

            if (!planning.CandidateJobs(day, settings, request.DurationMinutes, now).Contains(job))
            {
                return SchedulingErrors.SlotUnavailable;
            }
        }

        var candidates = request.EmployeeId is { } employeeId
            ? day.Employees.Where(e => e.EmployeeId == employeeId)
            : day.Employees;
        var location = new GeoLocation(request.Latitude, request.Longitude);
        var chosen = SlotPlanner.ChooseEmployee(candidates, job, location, settings.Travel, day.LocalDay);
        if (chosen is null)
        {
            return SchedulingErrors.SlotUnavailable;
        }

        var reservation = EmployeeReservation.Create(chosen.EmployeeId, job, location, request.ReferenceId, now);
        db.Add(reservation);
        await db.SaveChangesAsync(ct);
        return new Reservation(reservation.Id, reservation.EmployeeId, job);
    }
}
