using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Scheduling.Application;
using Najm.Modules.Scheduling.Domain;

namespace Najm.Modules.Scheduling.Infrastructure;

internal sealed class SchedulingModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "scheduling";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(ModelBuilder modelBuilder)
    {
        // Needed for the reservation exclusion constraint (employee_id WITH =, time range WITH &&).
        modelBuilder.HasPostgresExtension("btree_gist");

        modelBuilder.Entity<SchedulingSettings>(settings =>
        {
            settings.ToTable("scheduling_settings", Schema);
            settings.HasKey(s => s.Id);
            settings.Property(s => s.Id).ValueGeneratedNever();
            settings.Ignore(s => s.Travel);
            settings.Property(s => s.WeeklyHours)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => JsonSerializer.Deserialize<List<DayHours>>(v, JsonOptions) ?? new List<DayHours>(),
                    new ValueComparer<List<DayHours>>(
                        (a, b) => (a ?? new List<DayHours>()).SequenceEqual(b ?? new List<DayHours>()),
                        v => v.Aggregate(0, (hash, h) => HashCode.Combine(hash, h.GetHashCode())),
                        v => v.ToList()));
        });

        modelBuilder.Entity<BusinessClosure>(closure =>
        {
            closure.ToTable("business_closures", Schema);
            closure.HasKey(c => c.Id);
            closure.Property(c => c.Reason).HasMaxLength(200);
            closure.HasIndex(c => new { c.StartDate, c.EndDate });
        });

        modelBuilder.Entity<EmployeeReservation>(reservation =>
        {
            reservation.ToTable("employee_reservations", Schema);
            reservation.HasKey(r => r.Id);
            reservation.Ignore(r => r.Time);
            reservation.Ignore(r => r.Location);
            reservation.HasIndex(r => new { r.EmployeeId, r.StartsAt });
            reservation.HasIndex(r => r.ReferenceId);
        });
    }
}

/// <summary>Creates the default settings row at startup so reservations never insert it mid-transaction.</summary>
internal sealed partial class SchedulingSettingsInitializer(IServiceScopeFactory scopes, ILogger<SchedulingSettingsInitializer> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SchedulingSettingsService>().GetAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(logger, ex);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not initialize scheduling settings (are migrations applied?)")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
