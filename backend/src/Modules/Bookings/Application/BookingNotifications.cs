using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;
using Najm.Modules.Employees.Contracts;

namespace Najm.Modules.Bookings.Application;

/// <summary>
/// Turns the booking changes about to be saved into notifications for the customer and the employees involved.
/// It reads the status and assignment history rows every change already records, so all paths (customer, admin,
/// employee, automatic re-planning) notify the same way. Call it right before <c>SaveChangesAsync</c>; the
/// notifications are committed with the change.
/// </summary>
public sealed class BookingNotifications(NajmDbContext db, INotifier notifier, IEmployeeDirectory employees, BusinessTime time)
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Arabic = CreateArabic();

    public async Task CollectAsync(CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        var statusChanges = db.ChangeTracker.Entries<BookingStatusChange>()
            .Where(e => e.State == EntityState.Added).Select(e => e.Entity).OrderBy(c => c.At).ToList();
        var assignmentChanges = db.ChangeTracker.Entries<BookingAssignmentChange>()
            .Where(e => e.State == EntityState.Added).Select(e => e.Entity).OrderBy(c => c.At).ToList();
        if (statusChanges.Count == 0 && assignmentChanges.Count == 0)
        {
            return;
        }

        var bookings = db.ChangeTracker.Entries<Booking>().Select(e => e.Entity).ToDictionary(b => b.Id);
        var employeeIds = bookings.Values.Select(b => b.EmployeeId)
            .Concat(assignmentChanges.SelectMany(c => new[] { c.FromEmployeeId, c.ToEmployeeId }).OfType<Guid>())
            .Distinct().ToList();
        var staff = await employees.GetAsync(employeeIds, ct);

        foreach (var change in statusChanges)
        {
            if (bookings.TryGetValue(change.BookingId, out var booking))
            {
                OnStatus(booking, change, staff);
            }
        }

        foreach (var change in assignmentChanges)
        {
            if (bookings.TryGetValue(change.BookingId, out var booking))
            {
                OnAssignment(booking, change, staff);
            }
        }
    }

    private void OnStatus(Booking booking, BookingStatusChange change, IReadOnlyDictionary<Guid, EmployeeInfo> staff)
    {
        var customerEvent = change.ToStatus switch
        {
            BookingStatus.Confirmed when change.FromStatus is null => NotificationEvents.BookingConfirmed,
            BookingStatus.Cancelled => NotificationEvents.BookingCancelled,
            BookingStatus.OnTheWay => NotificationEvents.VisitOnTheWay,
            BookingStatus.Arrived => NotificationEvents.VisitArrived,
            BookingStatus.ServiceStarted => NotificationEvents.VisitStarted,
            BookingStatus.Completed => NotificationEvents.VisitCompleted,
            BookingStatus.CustomerUnavailable => NotificationEvents.VisitCustomerUnavailable,
            _ => null,
        };
        if (customerEvent is not null)
        {
            Notify(booking.CustomerId, NotificationAudience.Customer, customerEvent, booking, booking.StartsAt, staff.GetValueOrDefault(booking.EmployeeId));
        }

        // The employee loses a job that is cancelled before the service started.
        if (change.ToStatus == BookingStatus.Cancelled && staff.GetValueOrDefault(booking.EmployeeId) is { } employee)
        {
            Notify(employee.UserId, NotificationAudience.Employee, NotificationEvents.JobRemoved, booking, booking.StartsAt, employee);
        }
    }

    private void OnAssignment(Booking booking, BookingAssignmentChange change, IReadOnlyDictionary<Guid, EmployeeInfo> staff)
    {
        var from = change.FromEmployeeId is { } f ? staff.GetValueOrDefault(f) : null;
        var to = change.ToEmployeeId is { } t ? staff.GetValueOrDefault(t) : null;
        switch (change.Kind)
        {
            case AssignmentChangeKind.Assigned when to is not null:
                Notify(to.UserId, NotificationAudience.Employee, NotificationEvents.JobAssigned, booking, booking.StartsAt, to);
                break;

            case AssignmentChangeKind.Rescheduled:
                Notify(booking.CustomerId, NotificationAudience.Customer, NotificationEvents.BookingRescheduled, booking, booking.StartsAt, to);
                if (from is not null && to is not null && from.Id == to.Id)
                {
                    Notify(to.UserId, NotificationAudience.Employee, NotificationEvents.JobRescheduled, booking, booking.StartsAt, to);
                }
                else
                {
                    MovedBetween(booking, change, from, to);
                }

                break;

            case AssignmentChangeKind.Reassigned when from?.Id != to?.Id:
                MovedBetween(booking, change, from, to);
                break;
        }
    }

    private void MovedBetween(Booking booking, BookingAssignmentChange change, EmployeeInfo? from, EmployeeInfo? to)
    {
        if (from is not null)
        {
            Notify(from.UserId, NotificationAudience.Employee, NotificationEvents.JobRemoved, booking, change.FromStartsAt ?? booking.StartsAt, from);
        }

        if (to is not null)
        {
            Notify(to.UserId, NotificationAudience.Employee, NotificationEvents.JobAssigned, booking, booking.StartsAt, to);
        }
    }

    private void Notify(Guid userId, NotificationAudience audience, string eventKey, Booking booking, DateTimeOffset startsAt, EmployeeInfo? employee) =>
        notifier.Enqueue(new NotificationRequest(userId, audience, eventKey, Values(booking, startsAt, employee), booking.Id));

    /// <summary>Placeholder values in both languages.</summary>
    public Dictionary<string, LocalizedText> Values(Booking booking, DateTimeOffset startsAt, EmployeeInfo? employee)
    {
        var local = time.ToLocal(startsAt);
        return new Dictionary<string, LocalizedText>
        {
            ["reference"] = Same(booking.Reference),
            ["plate"] = Same(booking.PlateNumber),
            ["date"] = new(local.ToString("ddd d MMM", English), local.ToString("dddd d MMMM", Arabic)),
            ["time"] = new(local.ToString("h:mm tt", English), local.ToString("h:mm tt", Arabic)),
            ["employee"] = employee is null ? new("Our team", "فريقنا") : Same(employee.FullName),
        };
    }

    private static LocalizedText Same(string value) => new(value, value);

    /// <summary>Arabic names with the Gregorian calendar (some Arabic cultures default to Hijri).</summary>
    private static CultureInfo CreateArabic()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("ar-JO").Clone();
        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        return culture;
    }
}
