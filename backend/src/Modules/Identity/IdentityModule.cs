using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Identity.Application;
using Najm.Modules.Identity.Infrastructure;

namespace Najm.Modules.Identity;

public static class IdentityModule
{
    public const string AuthRateLimitPolicy = "auth";

    public static IHostApplicationBuilder AddIdentityModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;
        var environment = builder.Environment;

        services.AddOptions<OtpOptions>().Bind(configuration.GetSection(OtpOptions.SectionName));
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName));
        services.AddOptions<BootstrapOptions>().Bind(configuration.GetSection(BootstrapOptions.SectionName));

        var otp = configuration.GetSection(OtpOptions.SectionName).Get<OtpOptions>() ?? new OtpOptions();
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        var rateLimit = configuration.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>()
                        ?? new AuthRateLimitOptions();

        services.AddSingleton<IModuleModelConfiguration, IdentityModelConfiguration>();

        RegisterOtpProvider(services, otp, environment);
        services.AddSingleton(new OtpHasher(ResolveSecret(otp.HashKey, "Identity:Otp:HashKey", environment)));

        var signingKey = new SymmetricSecurityKey(ResolveSecret(jwt.SigningKey, "Identity:Jwt:SigningKey", environment));
        services.AddSingleton(new JwtSigningKey(signingKey));
        services.AddScoped<TokenIssuer>();
        services.AddScoped<AuthService>();
        services.AddScoped<Contracts.IStaffAccounts, StaffAccounts>();
        services.AddScoped<Contracts.IUserDirectory, UserDirectory>();
        services.AddHostedService<AdminBootstrapper>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = signingKey,
                    NameClaimType = NajmClaims.Subject,
                    RoleClaimType = NajmClaims.Role,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Customer, policy => policy.RequireRole(Roles.Customer))
            .AddPolicy(Policies.Employee, policy => policy.RequireRole(Roles.Employee))
            .AddPolicy(Policies.Admin, policy => policy.RequireRole(Roles.Admin));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = rateLimit.PermitsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });

        return builder;
    }

    private static void RegisterOtpProvider(IServiceCollection services, OtpOptions otp, IHostEnvironment environment)
    {
        switch (otp.Provider)
        {
            case "Fake":
                if (environment.IsProduction())
                {
                    throw new InvalidOperationException("The Fake OTP provider cannot be used in Production.");
                }

                services.AddSingleton<IOtpCodeGenerator>(new FixedOtpCodeGenerator(otp.FakeCode));
                services.AddSingleton<IOtpSender, FakeOtpSender>();
                break;

            // case "Hivouch": add the WhatsApp adapter once the API contract and credentials are supplied.
            default:
                throw new InvalidOperationException(
                    $"Unsupported OTP provider '{otp.Provider}'. Set Identity:Otp:Provider " +
                    "(\"Fake\" for local development; the Hivouch adapter is pending provider details).");
        }
    }

    /// <summary>
    /// Secrets must be configured outside Development. In Development a random per-process key is
    /// generated so no secret is committed (tokens become invalid when the API restarts).
    /// </summary>
    private static byte[] ResolveSecret(string? value, string settingName, IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            if (value.Length < 32)
            {
                throw new InvalidOperationException($"{settingName} must be at least 32 characters.");
            }

            return Encoding.UTF8.GetBytes(value);
        }

        if (environment.IsDevelopment())
        {
            return RandomNumberGenerator.GetBytes(32);
        }

        throw new InvalidOperationException($"{settingName} must be configured.");
    }
}
