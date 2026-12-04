using Najm.BuildingBlocks.Domain;
using Najm.Modules.Communications.Contracts;

namespace Najm.Modules.Communications.Domain;

/// <summary>External delivery channels. In-app notifications are the notification rows themselves.</summary>
public enum NotificationChannel
{
    Push,
    WhatsApp,
    Sms,
}

public enum DeliveryStatus
{
    Pending,
    Sent,
    Failed,

    /// <summary>Not attempted: no device registered, no mobile number, or too late to be useful.</summary>
    Skipped,
}

/// <summary>
/// One message to one user. Created by business modules in their own transaction (outbox); the dispatcher renders
/// the template (<see cref="ProcessedAt"/>) and creates a delivery per enabled external channel.
/// </summary>
public sealed class Notification
{
    private Notification() { }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public NotificationAudience Audience { get; private set; }

    public string Event { get; private set; } = null!;

    public Dictionary<string, LocalizedText> Values { get; private set; } = [];

    public Guid? BookingId { get; private set; }

    public string? DedupeKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Rendered when processed; the in-app list shows these.</summary>
    public LocalizedText? Title { get; private set; }

    public LocalizedText? Body { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>The template had in-app disabled: sent through other channels only.</summary>
    public bool HiddenInApp { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public static Notification Create(NotificationRequest request, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        UserId = request.UserId,
        Audience = request.Audience,
        Event = request.Event,
        Values = new Dictionary<string, LocalizedText>(request.Values),
        BookingId = request.BookingId,
        DedupeKey = request.DedupeKey,
        CreatedAt = now,
    };

    public void MarkProcessed(LocalizedText title, LocalizedText body, bool showInApp, DateTimeOffset now)
    {
        Title = title;
        Body = body;
        HiddenInApp = !showInApp;
        ProcessedAt = now;
    }

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
}

/// <summary>An attempt to deliver a notification through one external channel, with retries.</summary>
public sealed class NotificationDelivery
{
    public const int MaxAttempts = 5;

    private static readonly TimeSpan[] Backoff =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];

    private NotificationDelivery() { }

    public Guid Id { get; private set; }

    public Guid NotificationId { get; private set; }

    public Guid UserId { get; private set; }

    public NotificationChannel Channel { get; private set; }

    /// <summary>"ar" or "en": the recipient's language when the delivery was created.</summary>
    public string Language { get; private set; } = "ar";

    public DeliveryStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    /// <summary>Where it went (masked mobile, or the number of devices).</summary>
    public string? Recipient { get; private set; }

    public string? ProviderReference { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public uint Version { get; private set; }

    public static NotificationDelivery Create(Notification notification, NotificationChannel channel, string language, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        NotificationId = notification.Id,
        UserId = notification.UserId,
        Channel = channel,
        Language = language,
        Status = DeliveryStatus.Pending,
        NextAttemptAt = now,
        CreatedAt = now,
    };

    public void Sent(string? recipient, string? providerReference, DateTimeOffset now)
    {
        Attempts++;
        Status = DeliveryStatus.Sent;
        Recipient = recipient;
        ProviderReference = providerReference;
        LastError = null;
        SentAt = now;
    }

    public void Skip(string reason)
    {
        Status = DeliveryStatus.Skipped;
        LastError = reason;
    }

    /// <summary>Retries with backoff; gives up after <see cref="MaxAttempts"/> or on a permanent error.</summary>
    public void Fail(string error, bool permanent, string? recipient, DateTimeOffset now)
    {
        Attempts++;
        Recipient = recipient;
        LastError = error.Length > 500 ? error[..500] : error;
        if (permanent || Attempts >= MaxAttempts)
        {
            Status = DeliveryStatus.Failed;
            return;
        }

        NextAttemptAt = now + Backoff[Math.Min(Attempts - 1, Backoff.Length - 1)];
    }
}

/// <summary>A phone that receives push notifications for a signed-in user.</summary>
public sealed class UserDevice
{
    private UserDevice() { }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>FCM registration token (unique across users: a phone belongs to whoever signed in last).</summary>
    public string Token { get; private set; } = null!;

    public string Platform { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public static UserDevice Create(Guid userId, string token, string platform, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        UserId = userId,
        Token = token,
        Platform = platform,
        CreatedAt = now,
        LastSeenAt = now,
    };

    public void Refresh(Guid userId, string platform, DateTimeOffset now)
    {
        UserId = userId;
        Platform = platform;
        LastSeenAt = now;
    }
}
