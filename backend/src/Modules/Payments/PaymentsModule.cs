using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Payments.Application;
using Najm.Modules.Payments.Infrastructure;

namespace Najm.Modules.Payments;

public static class PaymentsModule
{
    public static IHostApplicationBuilder AddPaymentsModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton<IModuleModelConfiguration, PaymentsModelConfiguration>();
        services.AddSingleton(new PaymentsOptions(builder.Configuration["Business:Currency"] ?? "JOD"));
        services.AddScoped<PaymentService>();
        services.AddScoped<PaymentQueries>();
        services.AddScoped<Api.PaymentMapper>();
        return builder;
    }
}
