using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace Najm.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the real API against a throwaway PostgreSQL container with migrations applied.
/// Uses the Fake OTP provider, so <see cref="FakeCode"/> is the valid code for every challenge.
/// </summary>
public sealed class NajmApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string FakeCode = "123456";
    public const string BootstrapAdminMobile = "+962790000001";

    private static int _mobileCounter = Random.Shared.Next(1_000_000, 4_000_000);

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:16").Build();

    /// <summary>A unique, valid Jordanian mobile number in local format.</summary>
    public static string NewMobile() =>
        "078" + Interlocked.Increment(ref _mobileCounter).ToString("D7", System.Globalization.CultureInfo.InvariantCulture);

    public Task InitializeAsync() => _database.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
        if (Directory.Exists(StorageRoot))
        {
            Directory.Delete(StorageRoot, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Najm", _database.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Identity:Otp:Provider", "Fake");
        builder.UseSetting("Identity:Otp:FakeCode", FakeCode);
        builder.UseSetting("Identity:Otp:HashKey", "integration-tests-otp-hash-key-0123456789");
        builder.UseSetting("Identity:Jwt:SigningKey", "integration-tests-jwt-signing-key-0123456789");
        // Most tests sign in repeatedly; dedicated tests re-enable the real limits.
        builder.UseSetting("Identity:Otp:ResendCooldown", "00:00:00");
        builder.UseSetting("Identity:Otp:MaxRequestsPerHour", "1000");
        builder.UseSetting("Identity:RateLimit:PermitsPerMinute", "100000");
        builder.UseSetting("Identity:Bootstrap:AdminMobile", BootstrapAdminMobile);
        builder.UseSetting("Storage:Local:RootPath", StorageRoot);
        builder.UseSetting("Storage:UrlSigningKey", "integration-tests-url-signing-key-0123456789");
        // Tests run delivery and reminders explicitly (DispatchAllAsync / reminder job) instead of on a timer.
        builder.UseSetting("Notifications:Dispatcher:Enabled", "false");
        builder.UseSetting("Notifications:Reminders:Enabled", "false");
        builder.UseSetting("Notifications:Push:Provider", "Fake");
        builder.UseSetting("Notifications:WhatsApp:Provider", "Fake");
    }

    /// <summary>Uploaded files for this test run (deleted afterwards).</summary>
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "najm-tests-" + Guid.NewGuid().ToString("N"));

    /// <summary>A separate host (same database) with overridden settings and a controllable clock.</summary>
    public (WebApplicationFactory<Program> Factory, FakeTimeProvider Clock) WithClockAndSettings(
        IReadOnlyDictionary<string, string> settings)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var factory = WithWebHostBuilder(builder =>
        {
            // Tests move the fake clock across days; keep tokens issued on this host valid meanwhile.
            builder.UseSetting("Identity:Jwt:AccessTokenLifetime", "30.00:00:00");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                // Token lifetimes are checked against the fake clock too, so users can sign in on this host.
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                    options.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        // Accept tokens valid under the fake clock (issued by this host) or the real clock
                        // (issued by the main host, e.g. the bootstrap admin, whose OTPs must stay real-time).
                        bool ValidAt(DateTime now) =>
                            (notBefore is null || notBefore <= now.AddSeconds(30)) && (expires is null || expires > now);
                        return ValidAt(clock.GetUtcNow().UtcDateTime) || ValidAt(DateTime.UtcNow);
                    });
            });
        });
        return (factory, clock);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<NajmApiFactory>
{
    public const string Name = "api";
}

public static class ApiClientExtensions
{
    public static Task<HttpResponseMessage> RequestOtpAsync(this HttpClient client, string mobile, string app = "Customer") =>
        client.PostAsJsonAsync("/api/v1/auth/otp/request", new { mobile, app });

    public static Task<HttpResponseMessage> VerifyOtpAsync(this HttpClient client, string mobile, string code, string app = "Customer") =>
        client.PostAsJsonAsync("/api/v1/auth/otp/verify", new { mobile, code, app });

    /// <summary>Full OTP sign-in; returns the verify response body.</summary>
    public static async Task<JsonElement> SignInAsync(this HttpClient client, string mobile, string app = "Customer")
    {
        var request = await client.RequestOtpAsync(mobile, app);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, request.StatusCode);

        var verify = await client.VerifyOtpAsync(mobile, NajmApiFactory.FakeCode, app);
        Assert.Equal(System.Net.HttpStatusCode.OK, verify.StatusCode);
        return await verify.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static HttpClient WithBearer(this HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public static async Task<string?> ErrorCodeAsync(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
