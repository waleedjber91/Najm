using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Scheduling.Application;
using Najm.Modules.Scheduling.Contracts;
using Najm.Modules.Scheduling.Infrastructure;

namespace Najm.Modules.Scheduling;

public static class SchedulingModule
{
    public static IHostApplicationBuilder AddSchedulingModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton<IModuleModelConfiguration, SchedulingModelConfiguration>();
        services.AddScoped<SchedulingSettingsService>();
        services.AddScoped<PlanningService>();
        services.AddScoped<AvailabilityService>();
        services.AddScoped<Scheduler>();
        services.AddScoped<IScheduler>(sp => sp.GetRequiredService<Scheduler>());
        services.AddScoped<IEmployeeCommitments>(sp => sp.GetRequiredService<Scheduler>());
        services.AddHostedService<SchedulingSettingsInitializer>();
        return builder;
    }
}
