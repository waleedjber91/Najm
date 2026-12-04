using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Scheduling.Contracts;

namespace Najm.Modules.Bookings.Application;

/// <summary>
/// When an employee's shifts, unavailability or status change, their upcoming bookings that no longer fit are
/// moved to another eligible employee; bookings that cannot be moved are flagged for an admin and keep their
/// current assignment until resolved.
/// </summary>
internal sealed class RosterChangeHandler(
    NajmDbContext db, IScheduler scheduler, IEmployeeRoster roster, BookingNotifications notifications, TimeProvider clock)
    : IRosterChangeHandler
{
    public async Task<RosterImpact> EmployeeRosterChangedAsync(Guid employeeId, TimeRange range, string reason, CancellationToken ct)
    {
        // Lock first: any reservation committed before this point is visible below, and later ones see the new roster.
        await scheduler.AcquireLockAsync(ct);

        var now = clock.GetUtcNow();
        var bookings = await db.Set<Booking>()
            .Include(b => b.AssignmentHistory)
            .Where(b => b.EmployeeId == employeeId && b.Status == BookingStatus.Confirmed && b.ReservationId != null)
            .Where(b => b.StartsAt < range.End && range.Start < b.EndsAt && b.EndsAt > now)
            .OrderBy(b => b.StartsAt)
            .ToListAsync(ct);
        if (bookings.Count == 0)
        {
            return RosterImpact.None;
        }

        var span = new TimeRange(bookings.Min(b => b.StartsAt), bookings.Max(b => b.EndsAt));
        var windows = (await roster.GetWorkingTimeAsync(span, ct))
            .Where(w => w.EmployeeId == employeeId)
            .SelectMany(w => w.Windows)
            .ToList();

        int affected = 0, reassigned = 0, flagged = 0;
        foreach (var booking in bookings.Where(b => !windows.Any(w => w.Contains(b.Time))))
        {
            affected++;
            var reservation = await scheduler.ReserveAsync(
                new ReservationRequest(
                    booking.StartsAt, booking.DurationMinutes, booking.Latitude, booking.Longitude, booking.Id,
                    BypassBookingWindow: true),
                ct);
            if (reservation.IsSuccess)
            {
                await scheduler.ReleaseAsync(booking.ReservationId!.Value, ct);
                booking.Reassign(reservation.Value.EmployeeId, reservation.Value.ReservationId, BookingActor.System, reason, now);
                reassigned++;
            }
            else
            {
                booking.Flag(reason, now);
                flagged++;
            }
        }

        await notifications.CollectAsync(ct);
        await db.SaveChangesAsync(ct);
        return new RosterImpact(affected, reassigned, flagged);
    }
}
