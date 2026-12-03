namespace Najm.Modules.Identity.Domain;

public enum SessionRevocationReason
{
    Rotated,
    LoggedOut,
    ReuseDetected,
    AccountUnavailable,
}

/// <summary>A refresh-token session. Only a SHA-256 hash of the token is stored.</summary>
public sealed class RefreshSession
{
    private RefreshSession() { }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public ClientApp ClientApp { get; private set; }

    public string TokenHash { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public SessionRevocationReason? RevokedReason { get; private set; }

    public Guid? ReplacedBySessionId { get; private set; }

    public uint Version { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public static RefreshSession Create(Guid userId, ClientApp app, string tokenHash, DateTimeOffset now, TimeSpan lifetime) => new()
    {
        Id = Guid.CreateVersion7(now),
        UserId = userId,
        ClientApp = app,
        TokenHash = tokenHash,
        CreatedAt = now,
        ExpiresAt = now + lifetime,
    };

    public void Revoke(DateTimeOffset now, SessionRevocationReason reason, Guid? replacedBy = null)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokedReason = reason;
        ReplacedBySessionId = replacedBy;
    }
}
