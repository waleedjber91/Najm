using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Jobs;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;

namespace Najm.Modules.Bookings.Application;

/// <summary>
/// Sends the customer a reminder at each configured offset before a confirmed booking (default 24 hours and
/// 2 hours). A reminder is skipped when the booking was made after its reminder time, and is sent once per
/// appointment time (a rescheduled booking gets new reminders).
/// </summary>
public sealed class BookingReminderJob(
    NajmDbContext db,
    IReminderSchedule schedule,
    INotifier notifier,
    BookingNotifications format,
    TimeProvider clock) : IPeriodicJob
{
    /// <summary>A reminder still goes out this long after its time (covers restarts and slow ticks).</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(30);

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var offsets = await schedule.ReminderOffsetsAsync(ct);
        if (offsets.Count == 0)
        {
            return 0;
        }

        var now = clock.GetUtcNow();
        var horizon = now.AddMinutes(offsets.Max());
        var bookings = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.Status == BookingStatus.Confirmed && b.StartsAt > now && b.StartsAt <= horizon)
            .ToListAsync(ct);

        var due = new List<(Booking Booking, string Key)>();
        foreach (var booking in bookings)
        {
            // Nearest due offset only, so a late run never sends two reminders at once.
            var offset = offsets
                .Where(o => booking.StartsAt.AddMinutes(-o) is var at && at <= now && now < at + Grace && booking.CreatedAt <= at)
                .Order()
                .FirstOrDefault();
            if (offset > 0)
            {
                due.Add((booking, string.Create(CultureInfo.InvariantCulture, $"reminder:{booking.Id:N}:{offset}:{booking.StartsAt.ToUnixTimeSeconds()}")));
            }
        }

        var sent = await notifier.ExistingKeysAsync(due.Select(d => d.Key).ToList(), ct);
        var created = 0;
        foreach (var (booking, key) in due.Where(d => !sent.Contains(d.Key)))
        {
            notifier.Enqueue(new NotificationRequest(
                booking.CustomerId, NotificationAudience.Customer, NotificationEvents.BookingReminder,
                format.Values(booking, booking.StartsAt, null), booking.Id, key));
            created++;
        }

        if (created > 0)
        {
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Another instance queued the same reminders; the dedupe key kept them single.
                db.ChangeTracker.Clear();
                return 0;
            }
        }

        return created;
    }
}
