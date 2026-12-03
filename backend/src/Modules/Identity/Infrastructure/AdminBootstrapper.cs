using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Identity.Application;
using Najm.Modules.Identity.Domain;

namespace Najm.Modules.Identity.Infrastructure;

/// <summary>
/// Creates the first Admin account from <c>Identity:Bootstrap:AdminMobile</c> so the dashboard can be
/// used before admin user management exists. Runs after migrations; does nothing if not configured.
/// </summary>
internal sealed partial class AdminBootstrapper(
    IServiceScopeFactory scopeFactory,
    IOptions<BootstrapOptions> options,
    TimeProvider clock,
    ILogger<AdminBootstrapper> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var configured = options.Value.AdminMobile;
        if (string.IsNullOrWhiteSpace(configured))
        {
            return;
        }

        if (!MobileNumber.TryNormalize(configured, out var mobile))
        {
            LogInvalidMobile(logger);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NajmDbContext>();
        var existing = await db.Set<User>().SingleOrDefaultAsync(u => u.MobileNumber == mobile, cancellationToken);
        if (existing is null)
        {
            db.Add(User.Create(mobile, UserRole.Admin, clock.GetUtcNow()));
            await db.SaveChangesAsync(cancellationToken);
            LogCreated(logger);
        }
        else if (existing.Role != UserRole.Admin)
        {
            LogRoleConflict(logger, existing.Role);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identity:Bootstrap:AdminMobile is not a valid Jordanian mobile number; skipping admin bootstrap")]
    private static partial void LogInvalidMobile(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap admin account created")]
    private static partial void LogCreated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bootstrap admin mobile already belongs to a {Role} account; not changed")]
    private static partial void LogRoleConflict(ILogger logger, UserRole role);
}
