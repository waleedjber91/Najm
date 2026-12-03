using System.Net;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Identity;

/// <summary>OTP throttling and expiry, using production-like limits and a controllable clock.</summary>
[Collection(ApiTestGroup.Name)]
public class OtpLimitsTests(NajmApiFactory factory)
{
    private static readonly Dictionary<string, string> RealLimits = new()
    {
        ["Identity:Otp:ResendCooldown"] = "00:01:00",
        ["Identity:Otp:MaxRequestsPerHour"] = "3",
        ["Identity:Otp:Lifetime"] = "00:05:00",
    };

    [Fact]
    public async Task Resend_within_cooldown_is_rejected_with_retry_after()
    {
        var (host, clock) = factory.WithClockAndSettings(RealLimits);
        await using var ownedHost = host;
        using var client = host.CreateClient();
        var mobile = NajmApiFactory.NewMobile();

        Assert.Equal(HttpStatusCode.Accepted, (await client.RequestOtpAsync(mobile)).StatusCode);

        clock.Advance(TimeSpan.FromSeconds(20));
        var tooSoon = await client.RequestOtpAsync(mobile);
        Assert.Equal(HttpStatusCode.TooManyRequests, tooSoon.StatusCode);
        Assert.Equal("identity.otp_cooldown", await tooSoon.ErrorCodeAsync());
        Assert.Equal(TimeSpan.FromSeconds(40), tooSoon.Headers.RetryAfter?.Delta);

        clock.Advance(TimeSpan.FromSeconds(41));
        Assert.Equal(HttpStatusCode.Accepted, (await client.RequestOtpAsync(mobile)).StatusCode);
    }

    [Fact]
    public async Task Hourly_request_limit_is_enforced()
    {
        var (host, clock) = factory.WithClockAndSettings(RealLimits);
        await using var ownedHost = host;
        using var client = host.CreateClient();
        var mobile = NajmApiFactory.NewMobile();

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await client.RequestOtpAsync(mobile)).StatusCode);
            clock.Advance(TimeSpan.FromMinutes(2));
        }

        var limited = await client.RequestOtpAsync(mobile);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("identity.otp_hourly_limit", await limited.ErrorCodeAsync());
    }

    [Fact]
    public async Task Expired_code_is_rejected()
    {
        var (host, clock) = factory.WithClockAndSettings(RealLimits);
        await using var ownedHost = host;
        using var client = host.CreateClient();
        var mobile = NajmApiFactory.NewMobile();
        await client.RequestOtpAsync(mobile);

        clock.Advance(TimeSpan.FromMinutes(6));
        var verify = await client.VerifyOtpAsync(mobile, NajmApiFactory.FakeCode);

        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
        Assert.Equal("identity.otp_expired", await verify.ErrorCodeAsync());
    }

    [Fact]
    public async Task Auth_endpoints_are_rate_limited_per_client()
    {
        var (host, _) = factory.WithClockAndSettings(new Dictionary<string, string>
        {
            ["Identity:RateLimit:PermitsPerMinute"] = "2",
        });
        using var client = host.CreateClient();

        await client.RequestOtpAsync("bad");
        await client.RequestOtpAsync("bad");
        var third = await client.RequestOtpAsync("bad");

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }
}
