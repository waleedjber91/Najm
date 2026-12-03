namespace Najm.Modules.Identity.Application;

public sealed class OtpOptions
{
    public const string SectionName = "Identity:Otp";

    /// <summary>OTP delivery provider. <c>Fake</c> (development/testing only) or a real provider such as <c>Hivouch</c> (added once its API contract is supplied).</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>Fixed code accepted by the Fake provider. Never used in production.</summary>
    public string FakeCode { get; set; } = "123456";

    /// <summary>HMAC key used to hash OTP codes at rest. Required outside Development.</summary>
    public string? HashKey { get; set; }

    public int CodeLength { get; set; } = 6;

    public TimeSpan Lifetime { get; set; } = TimeSpan.FromMinutes(5);

    public TimeSpan ResendCooldown { get; set; } = TimeSpan.FromSeconds(60);

    public int MaxAttempts { get; set; } = 5;

    public int MaxRequestsPerHour { get; set; } = 5;
}

public sealed class JwtOptions
{
    public const string SectionName = "Identity:Jwt";

    public string Issuer { get; set; } = "najm-api";

    public string Audience { get; set; } = "najm-apps";

    /// <summary>HMAC-SHA256 signing key (at least 32 characters). Required outside Development.</summary>
    public string? SigningKey { get; set; }

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(30);
}

public sealed class AuthRateLimitOptions
{
    public const string SectionName = "Identity:RateLimit";

    /// <summary>Requests per minute per client IP across all /auth endpoints.</summary>
    public int PermitsPerMinute { get; set; } = 20;
}

public sealed class BootstrapOptions
{
    public const string SectionName = "Identity:Bootstrap";

    /// <summary>If set, an Admin user with this mobile number is created at startup when missing.</summary>
    public string? AdminMobile { get; set; }
}
