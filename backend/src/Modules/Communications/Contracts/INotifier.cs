using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Communications.Contracts;

/// <summary>Who a notification is for; decides the language source and which app shows it.</summary>
public enum NotificationAudience
{
    Customer,
    Employee,
}

/// <summary>
/// A notification to send. <paramref name="Event"/> selects the template (see <c>NotificationEvents</c>);
/// <paramref name="Values"/> fill its placeholders in both languages. <paramref name="DedupeKey"/> makes the request
/// idempotent per user (for example one reminder per booking and offset).
/// </summary>
public sealed record NotificationRequest(
    Guid UserId,
    NotificationAudience Audience,
    string Event,
    IReadOnlyDictionary<string, LocalizedText> Values,
    Guid? BookingId = null,
    string? DedupeKey = null);

/// <summary>
/// Queues notifications in the caller's unit of work (the shared database context), so a notification exists only
/// if the change that caused it is committed. Delivery happens later in the background and never blocks the caller.
/// </summary>
public interface INotifier
{
    void Enqueue(NotificationRequest request);

    /// <summary>Which of the given dedupe keys were already used (by any user).</summary>
    Task<IReadOnlySet<string>> ExistingKeysAsync(IReadOnlyCollection<string> dedupeKeys, CancellationToken ct);
}

/// <summary>Admin-configured reminder timing, read by the module that owns the appointments.</summary>
public interface IReminderSchedule
{
    /// <summary>Minutes before the appointment at which to remind the customer (enabled offsets only, largest first).</summary>
    Task<IReadOnlyList<int>> ReminderOffsetsAsync(CancellationToken ct);
}
