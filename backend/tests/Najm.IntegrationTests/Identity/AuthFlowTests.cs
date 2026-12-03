using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Identity;

[Collection(ApiTestGroup.Name)]
public class AuthFlowTests(NajmApiFactory factory)
{
    [Fact]
    public async Task New_customer_signs_in_with_otp_and_reads_own_profile()
    {
        using var client = factory.CreateClient();
        var mobile = NajmApiFactory.NewMobile();

        var request = await client.RequestOtpAsync(mobile);
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);

        var verify = await client.VerifyOtpAsync(mobile, NajmApiFactory.FakeCode);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var auth = await verify.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(auth.GetProperty("user").GetProperty("isNewUser").GetBoolean());
        Assert.Equal("Customer", auth.GetProperty("user").GetProperty("role").GetString());
        Assert.Equal("+962" + mobile[1..], auth.GetProperty("user").GetProperty("mobile").GetString());

        client.WithBearer(auth.GetProperty("accessToken").GetString()!);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/me");
        Assert.Equal(auth.GetProperty("user").GetProperty("id").GetString(), me.GetProperty("id").GetString());
        Assert.Equal("+962" + mobile[1..], me.GetProperty("mobile").GetString());
    }

    [Fact]
    public async Task Returning_customer_is_not_new()
    {
        using var client = factory.CreateClient();
        var mobile = NajmApiFactory.NewMobile();

        var first = await client.SignInAsync(mobile);
        var second = await client.SignInAsync(mobile);

        Assert.Equal(first.GetProperty("user").GetProperty("id").GetString(), second.GetProperty("user").GetProperty("id").GetString());
        Assert.False(second.GetProperty("user").GetProperty("isNewUser").GetBoolean());
    }

    [Fact]
    public async Task Wrong_codes_lock_the_challenge_after_max_attempts()
    {
        using var client = factory.CreateClient();
        var mobile = NajmApiFactory.NewMobile();
        await client.RequestOtpAsync(mobile);

        for (var i = 0; i < 4; i++)
        {
            var wrong = await client.VerifyOtpAsync(mobile, "000000");
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
            Assert.Equal("identity.otp_invalid", await wrong.ErrorCodeAsync());
        }

        var fifth = await client.VerifyOtpAsync(mobile, "000000");
        Assert.Equal(HttpStatusCode.TooManyRequests, fifth.StatusCode);
        Assert.Equal("identity.otp_attempts_exceeded", await fifth.ErrorCodeAsync());

        var correctAfterLock = await client.VerifyOtpAsync(mobile, NajmApiFactory.FakeCode);
        Assert.Equal(HttpStatusCode.BadRequest, correctAfterLock.StatusCode);
    }

    [Fact]
    public async Task Concurrent_verifications_of_one_challenge_sign_in_only_once()
    {
        var mobile = NajmApiFactory.NewMobile();
        using (var setup = factory.CreateClient())
        {
            await setup.RequestOtpAsync(mobile);
        }

        var attempts = Enumerable.Range(0, 8).Select(async _ =>
        {
            using var client = factory.CreateClient();
            return (await client.VerifyOtpAsync(mobile, NajmApiFactory.FakeCode)).StatusCode;
        });
        var results = await Task.WhenAll(attempts);

        Assert.Equal(1, results.Count(s => s == HttpStatusCode.OK));
        Assert.All(results.Where(s => s != HttpStatusCode.OK), s => Assert.Equal(HttpStatusCode.BadRequest, s));
    }

    [Fact]
    public async Task Invalid_mobile_error_is_localized_with_stable_code()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");

        var response = await client.RequestOtpAsync("12345");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("identity.mobile_invalid", body.GetProperty("code").GetString());
        Assert.Contains("أدخل رقم هاتف أردني", body.GetProperty("title").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Employee_app_does_not_sign_in_unknown_numbers()
    {
        using var client = factory.CreateClient();
        var mobile = NajmApiFactory.NewMobile();

        // Same response as a real send, so staff numbers cannot be enumerated.
        var request = await client.RequestOtpAsync(mobile, "Employee");
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);

        var verify = await client.VerifyOtpAsync(mobile, NajmApiFactory.FakeCode, "Employee");
        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
    }

    [Fact]
    public async Task Customer_cannot_sign_in_to_admin_app()
    {
        using var client = factory.CreateClient();
        var mobile = NajmApiFactory.NewMobile();
        await client.SignInAsync(mobile);

        await client.RequestOtpAsync(mobile, "Admin");
        var verify = await client.VerifyOtpAsync(mobile, NajmApiFactory.FakeCode, "Admin");

        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
    }

    [Fact]
    public async Task Bootstrapped_admin_signs_in_but_cannot_use_customer_endpoints()
    {
        using var client = factory.CreateClient();

        var auth = await client.SignInAsync(NajmApiFactory.BootstrapAdminMobile, "Admin");
        Assert.Equal("Admin", auth.GetProperty("user").GetProperty("role").GetString());

        client.WithBearer(auth.GetProperty("accessToken").GetString()!);
        var me = await client.GetAsync(new Uri("/api/v1/me", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, me.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoint_requires_token()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/api/v1/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_tokens_and_reuse_revokes_all_sessions()
    {
        using var client = factory.CreateClient();
        var auth = await client.SignInAsync(NajmApiFactory.NewMobile());
        var original = auth.GetProperty("refreshToken").GetString();

        var rotated = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = original });
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var newRefresh = (await rotated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString();
        Assert.NotEqual(original, newRefresh);

        // Replaying the old token is treated as theft...
        var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = original });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("identity.session_invalid", await replay.ErrorCodeAsync());

        // ...which also ends the legitimately rotated session.
        var afterReuse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = newRefresh });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token()
    {
        using var client = factory.CreateClient();
        var auth = await client.SignInAsync(NajmApiFactory.NewMobile());
        var refreshToken = auth.GetProperty("refreshToken").GetString();

        var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }
}
