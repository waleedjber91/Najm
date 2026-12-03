namespace Najm.Modules.Identity.Contracts;

public sealed record UserSummary(Guid UserId, string MobileNumber, string Role, bool IsActive, DateTimeOffset CreatedAt);

/// <summary>Read-only user lookups for other modules (admin customer search, booking lists).</summary>
public interface IUserDirectory
{
    Task<IReadOnlyDictionary<Guid, UserSummary>> GetAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);

    /// <summary>
    /// Customers whose mobile contains <paramref name="mobileDigits"/> (any format; Arabic digits allowed), newest
    /// first. With no digits, the newest customers.
    /// </summary>
    Task<IReadOnlyList<UserSummary>> SearchCustomersAsync(string? mobileDigits, int limit, CancellationToken ct);
}
