using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Scheduling.Contracts;

/// <param name="StartsAt">Appointment start; must be one of the fixed start times unless <paramref name="BypassBookingWindow"/>.</param>
/// <param name="EmployeeId">Assign this employee (manual admin assignment) instead of choosing automatically.</param>
/// <param name="BypassBookingWindow">Skip lead-time, horizon, opening-hours and fixed-start rules (admin operations only).
/// Employee shift, overlap and travel rules always apply.</param>
public sealed record ReservationRequest(
    DateTimeOffset StartsAt,
    int DurationMinutes,
    double Latitude,
    double Longitude,
    Guid? ReferenceId = null,
    Guid? EmployeeId = null,
    bool BypassBookingWindow = false);

public sealed record Reservation(Guid ReservationId, Guid EmployeeId, TimeRange Time);

/// <summary>Concurrency-safe capacity reservation with automatic employee assignment.</summary>
public interface IScheduler
{
    /// <summary>
    /// Revalidates the slot and assigns an employee. Joins the caller's open transaction if there is one
    /// (so a booking and its reservation commit together); otherwise uses its own.
    /// </summary>
    Task<Result<Reservation>> ReserveAsync(ReservationRequest request, CancellationToken ct);

    /// <summary>Frees the capacity (cancellation, reschedule). Idempotent.</summary>
    Task ReleaseAsync(Guid reservationId, CancellationToken ct);

    /// <summary>
    /// Takes the reservation lock for the caller's open transaction (held until it ends). Use it before reading
    /// reservations in order to change several of them consistently (group bookings, reschedules, re-planning).
    /// </summary>
    Task AcquireLockAsync(CancellationToken ct);
}

/// <summary>Booking-policy settings owned by Scheduling and used by Bookings.</summary>
public interface ISchedulingPolicy
{
    /// <summary>Customers may cancel or reschedule only while more than this remains before the appointment.</summary>
    Task<TimeSpan> CustomerChangeCutoffAsync(CancellationToken ct);
}
