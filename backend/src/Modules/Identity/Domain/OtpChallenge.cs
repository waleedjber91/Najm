namespace Najm.Modules.Identity.Domain;

public enum OtpVerificationOutcome
{
    Verified,
    Invalid,
    Expired,
    AttemptsExceeded,
}

/// <summary>A one-time-password challenge. The code itself is never stored, only a keyed hash.</summary>
public sealed class OtpChallenge
{
    private OtpChallenge() { }

    public Guid Id { get; private set; }

    public string MobileNumber { get; private set; } = null!;

    public ClientApp ClientApp { get; private set; }

    public string Purpose { get; private set; } = null!;

    public string Provider { get; private set; } = null!;

    public string? ProviderReference { get; private set; }

    public string CodeHash { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public int AttemptCount { get; private set; }

    public int MaxAttempts { get; private set; }

    public bool DeliveryFailed { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    /// <summary>Set when the challenge can no longer be used (verified, exhausted or undeliverable).</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin) so parallel guesses cannot exceed the attempt limit.</summary>
    public uint Version { get; private set; }

    public const string LoginPurpose = "Login";

    public static OtpChallenge Create(
        string normalizedMobile,
        ClientApp app,
        string provider,
        DateTimeOffset now,
        TimeSpan lifetime,
        int maxAttempts,
        Func<Guid, string> hashCodeForId)
    {
        var id = Guid.CreateVersion7(now);
        return new OtpChallenge
        {
            Id = id,
            MobileNumber = normalizedMobile,
            ClientApp = app,
            Purpose = LoginPurpose,
            Provider = provider,
            CodeHash = hashCodeForId(id),
            CreatedAt = now,
            ExpiresAt = now + lifetime,
            MaxAttempts = maxAttempts,
        };
    }

    public void MarkSent(string? providerReference) => ProviderReference = providerReference;

    public void MarkDeliveryFailed(DateTimeOffset now)
    {
        DeliveryFailed = true;
        ClosedAt = now;
    }

    public OtpVerificationOutcome RegisterAttempt(bool codeMatches, DateTimeOffset now)
    {
        if (ClosedAt is not null)
        {
            return OtpVerificationOutcome.Invalid;
        }

        if (now >= ExpiresAt)
        {
            ClosedAt = now;
            return OtpVerificationOutcome.Expired;
        }

        AttemptCount++;

        if (codeMatches)
        {
            VerifiedAt = now;
            ClosedAt = now;
            return OtpVerificationOutcome.Verified;
        }

        if (AttemptCount >= MaxAttempts)
        {
            ClosedAt = now;
            return OtpVerificationOutcome.AttemptsExceeded;
        }

        return OtpVerificationOutcome.Invalid;
    }
}
