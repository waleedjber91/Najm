using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Najm.BuildingBlocks.Infrastructure.Jobs;

/// <summary>
/// Runs scoped background jobs on an interval (notification delivery, booking reminders). Failures are logged and
/// retried on the next tick; they never affect requests.
/// </summary>
public sealed partial class PeriodicJob<TJob>(IServiceScopeFactory scopes, PeriodicJobOptions options, ILogger<PeriodicJob<TJob>> logger)
    : BackgroundService
    where TJob : class, IPeriodicJob
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var didWork = false;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                didWork = await scope.ServiceProvider.GetRequiredService<TJob>().RunOnceAsync(stoppingToken) > 0;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, typeof(TJob).Name, ex);
            }

            try
            {
                // Straight on while there is a backlog; otherwise wait.
                await Task.Delay(didWork ? TimeSpan.FromMilliseconds(200) : options.Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Background job {Job} failed")]
    private static partial void LogFailed(ILogger logger, string job, Exception exception);
}

public interface IPeriodicJob
{
    /// <summary>One pass; returns how many items were handled (0 = idle).</summary>
    Task<int> RunOnceAsync(CancellationToken ct);
}

public sealed record PeriodicJobOptions(TimeSpan Interval);

public static class PeriodicJobExtensions
{
    /// <summary>Runs <typeparamref name="TJob"/> (a scoped service) every <paramref name="interval"/> in the background.</summary>
    public static IServiceCollection AddPeriodicJob<TJob>(this IServiceCollection services, TimeSpan interval)
        where TJob : class, IPeriodicJob =>
        services.AddHostedService(sp => new PeriodicJob<TJob>(
            sp.GetRequiredService<IServiceScopeFactory>(),
            new PeriodicJobOptions(interval),
            sp.GetRequiredService<ILogger<PeriodicJob<TJob>>>()));
}
