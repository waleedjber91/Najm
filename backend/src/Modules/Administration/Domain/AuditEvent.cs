namespace Najm.Modules.Administration.Domain;

/// <summary>
/// One successful change made through the admin API: who, what, on which record, and the (sanitized) request.
/// Written automatically for every admin write; never edited or deleted.
/// </summary>
public sealed class AuditEvent
{
    public const int MaxDetails = 4000;
    public const int MaxReason = 300;

    private AuditEvent()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Insertion order (database identity): keeps entries in order even when written in the same instant.</summary>
    public long Sequence { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? ActorId { get; private set; }

    public string? ActorMobile { get; private set; }

    /// <summary>Controller and action, e.g. <c>Coupons.Create</c>.</summary>
    public string Action { get; private set; } = "";

    /// <summary>What was changed, e.g. <c>Coupons</c>, <c>Attendance</c>.</summary>
    public string EntityType { get; private set; } = "";

    public string? EntityId { get; private set; }

    public string Method { get; private set; } = "";

    public string Path { get; private set; } = "";

    public int StatusCode { get; private set; }

    /// <summary>The reason given with the change, when there was one.</summary>
    public string? Reason { get; private set; }

    /// <summary>The request arguments as JSON, with secrets removed and long values cut.</summary>
    public string? Details { get; private set; }

    public string? IpAddress { get; private set; }

    public static AuditEvent Create(
        DateTimeOffset now,
        Guid? actorId,
        string? actorMobile,
        string action,
        string entityType,
        string? entityId,
        string method,
        string path,
        int statusCode,
        string? reason,
        string? details,
        string? ipAddress) => new()
    {
        Id = Guid.CreateVersion7(now),
        OccurredAt = now,
        ActorId = actorId,
        ActorMobile = Cut(actorMobile, 20),
        Action = Cut(action, 100)!,
        EntityType = Cut(entityType, 50)!,
        EntityId = Cut(entityId, 100),
        Method = method,
        Path = Cut(path, 300)!,
        StatusCode = statusCode,
        Reason = Cut(reason, MaxReason),
        Details = Cut(details, MaxDetails),
        IpAddress = Cut(ipAddress, 45),
    };

    private static string? Cut(string? value, int max) => value is null || value.Length <= max ? value : value[..(max - 1)] + "…";
}
