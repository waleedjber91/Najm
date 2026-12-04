using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Jobs;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;
using Najm.Modules.Communications.Infrastructure;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Communications.Application;

/// <summary>
/// Background delivery: renders queued notifications with the current templates, then sends due deliveries through
/// the configured providers with retries. Rows are claimed with <c>FOR UPDATE SKIP LOCKED</c>, so several API
/// instances can run it at once.
/// </summary>
public sealed class NotificationDispatcher(
    NajmDbContext db,
    TemplateService templates,
    ICustomerAssets customers,
    IUserDirectory users,
    IEnumerable<ITextMessageSender> textSenders,
    TimeProvider clock,
    IPushSender? push = null) : IPeriodicJob
{
    private const int BatchSize = 50;

    /// <summary>Messages older than this are not worth sending any more (for example a late "on the way").</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(6);

    /// <summary>Processes one batch of new notifications and one batch of due deliveries. Returns the work done.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct) => await ProcessNewAsync(ct) + await SendDueAsync(ct);

    private async Task<int> ProcessNewAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var batch = await db.Set<Notification>()
            .FromSql($"SELECT * FROM communications.notifications WHERE processed_at IS NULL ORDER BY created_at LIMIT {BatchSize} FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);
        if (batch.Count == 0)
        {
            return 0;
        }

        var effective = await templates.EffectiveAsync(ct);
        var languages = await LanguagesAsync(batch, ct);
        var text = textSenders.Select(s => s.Channel).ToHashSet();
        foreach (var notification in batch)
        {
            var template = effective[notification.Event];
            notification.MarkProcessed(
                NotificationTemplate.Render(template.Title, notification.Values),
                NotificationTemplate.Render(template.Body, notification.Values),
                template.InApp,
                now);

            var language = languages.GetValueOrDefault(notification.UserId, "ar");
            if (template.Push && push is not null)
            {
                db.Add(NotificationDelivery.Create(notification, NotificationChannel.Push, language, now));
            }

            if (template.WhatsApp && text.Contains(NotificationChannel.WhatsApp))
            {
                db.Add(NotificationDelivery.Create(notification, NotificationChannel.WhatsApp, language, now));
            }

            if (template.Sms && text.Contains(NotificationChannel.Sms))
            {
                db.Add(NotificationDelivery.Create(notification, NotificationChannel.Sms, language, now));
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return batch.Count;
    }

    private async Task<int> SendDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var due = await db.Set<NotificationDelivery>()
            .FromSql($"SELECT *, xmin FROM communications.notification_deliveries WHERE status = 'Pending' AND next_attempt_at <= {now} ORDER BY next_attempt_at LIMIT {BatchSize} FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);
        if (due.Count == 0)
        {
            return 0;
        }

        var notificationIds = due.Select(d => d.NotificationId).Distinct().ToList();
        var notifications = await db.Set<Notification>().AsNoTracking()
            .Where(n => notificationIds.Contains(n.Id)).ToDictionaryAsync(n => n.Id, ct);
        var userIds = due.Select(d => d.UserId).Distinct().ToList();
        var devices = (await db.Set<UserDevice>().Where(d => userIds.Contains(d.UserId)).ToListAsync(ct))
            .ToLookup(d => d.UserId);
        var mobiles = await users.GetAsync(userIds, ct);

        foreach (var delivery in due)
        {
            var notification = notifications[delivery.NotificationId];
            if (now - notification.CreatedAt > MaxAge)
            {
                delivery.Skip("expired");
                continue;
            }

            var ar = delivery.Language == "ar";
            var title = ar ? notification.Title!.Ar : notification.Title!.En;
            var body = ar ? notification.Body!.Ar : notification.Body!.En;
            try
            {
                if (delivery.Channel == NotificationChannel.Push)
                {
                    await SendPushAsync(delivery, notification, devices[delivery.UserId].ToList(), title, body, now, ct);
                }
                else
                {
                    var mobile = mobiles.GetValueOrDefault(delivery.UserId)?.MobileNumber;
                    var sender = textSenders.FirstOrDefault(s => s.Channel == delivery.Channel);
                    if (mobile is null || sender is null)
                    {
                        delivery.Skip(mobile is null ? "no_mobile" : "channel_disabled");
                        continue;
                    }

                    var result = await sender.SendAsync(mobile, $"{title}\n{body}", delivery.Language, ct);
                    Record(delivery, result, Mask(mobile), now);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                delivery.Fail(ex.Message, permanent: false, delivery.Recipient, now);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return due.Count;
    }

    private async Task SendPushAsync(
        NotificationDelivery delivery, Notification notification, List<UserDevice> devices, string title, string body,
        DateTimeOffset now, CancellationToken ct)
    {
        if (push is null)
        {
            delivery.Skip("channel_disabled");
            return;
        }

        if (devices.Count == 0)
        {
            delivery.Skip("no_device");
            return;
        }

        var data = new Dictionary<string, string> { ["event"] = notification.Event, ["notificationId"] = notification.Id.ToString() };
        if (notification.BookingId is { } bookingId)
        {
            data["bookingId"] = bookingId.ToString();
        }

        var result = await push.SendAsync(new PushMessage(devices.Select(d => d.Token).ToList(), title, body, data), ct);
        if (result.InvalidTokens is { Count: > 0 } invalid)
        {
            db.RemoveRange(devices.Where(d => invalid.Contains(d.Token)));
        }

        Record(delivery, result, $"{devices.Count} device(s)", now);
    }

    private static void Record(NotificationDelivery delivery, SendResult result, string recipient, DateTimeOffset now)
    {
        if (result.Success)
        {
            delivery.Sent(recipient, result.ProviderReference, now);
        }
        else
        {
            delivery.Fail(result.Error ?? "unknown", result.Permanent, recipient, now);
        }
    }

    /// <summary>Customers choose their language; employees get Arabic.</summary>
    private async Task<Dictionary<Guid, string>> LanguagesAsync(IReadOnlyList<Notification> batch, CancellationToken ct)
    {
        var customerIds = batch.Where(n => n.Audience == NotificationAudience.Customer).Select(n => n.UserId).Distinct().ToList();
        var profiles = customerIds.Count == 0 ? new Dictionary<Guid, CustomerProfileInfo>() : await customers.GetProfilesAsync(customerIds, ct);
        return profiles.ToDictionary(p => p.Key, p => p.Value.PreferredLanguage == "en" ? "en" : "ar");
    }

    /// <summary>"+962791234567" → "+96279*****67": enough for support, not a full number in logs.</summary>
    public static string Mask(string mobile) =>
        mobile.Length <= 7 ? "***" : string.Concat(mobile.AsSpan(0, 6), new string('*', mobile.Length - 8), mobile.AsSpan(mobile.Length - 2));
}
