using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Coverage.Application;
using Najm.Modules.Coverage.Contracts;
using Najm.Modules.Coverage.Infrastructure;

namespace Najm.Modules.Coverage;

public static class CoverageModule
{
    public static IHostApplicationBuilder AddCoverageModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IModuleModelConfiguration, CoverageModelConfiguration>();
        builder.Services.AddScoped<CoverageService>();
        builder.Services.AddScoped<ICoverageService>(sp => sp.GetRequiredService<CoverageService>());
        return builder;
    }
}
