namespace Najm.Modules.Customers.Domain;

/// <summary>Customer profile, keyed by the Identity user id (no cross-module navigation).</summary>
public sealed class CustomerProfile
{
    public static readonly IReadOnlySet<string> SupportedLanguages = new HashSet<string>(StringComparer.Ordinal) { "ar", "en" };

    private CustomerProfile() { }

    public Guid UserId { get; private set; }

    public string? FullName { get; private set; }

    public string? Email { get; private set; }

    /// <summary>"ar" or "en"; drives app language and notification templates.</summary>
    public string PreferredLanguage { get; private set; } = "ar";

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static CustomerProfile Create(Guid userId, string preferredLanguage, DateTimeOffset now) => new()
    {
        UserId = userId,
        PreferredLanguage = SupportedLanguages.Contains(preferredLanguage) ? preferredLanguage : "ar",
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void Update(string? fullName, string? email, string preferredLanguage, DateTimeOffset now)
    {
        FullName = fullName;
        Email = email;
        PreferredLanguage = preferredLanguage;
        UpdatedAt = now;
    }
}
