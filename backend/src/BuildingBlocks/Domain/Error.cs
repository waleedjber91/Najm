namespace Najm.BuildingBlocks.Domain;

public enum ErrorType
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    TooManyRequests,
    Unavailable,
}

/// <summary>
/// A business error with a stable machine-readable <see cref="Code"/> and a localized message.
/// Clients should branch on <see cref="Code"/>, never on the message text.
/// </summary>
public sealed record Error(string Code, ErrorType Type, LocalizedText Message)
{
    /// <summary>Optional hint for <see cref="ErrorType.TooManyRequests"/> errors.</summary>
    public TimeSpan? RetryAfter { get; init; }
}
