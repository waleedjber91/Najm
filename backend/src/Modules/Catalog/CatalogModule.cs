using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Application;
using Najm.Modules.Catalog.Contracts;
using Najm.Modules.Catalog.Infrastructure;

namespace Najm.Modules.Catalog;

public static class CatalogModule
{
    public static IHostApplicationBuilder AddCatalogModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton<IModuleModelConfiguration, CatalogModelConfiguration>();
        services.AddScoped(typeof(LookupAdminService<>));
        services.AddScoped<CatalogAdminService>();
        services.AddScoped<VehicleMakeLogoService>();
        services.AddScoped<CatalogQueryService>();
        services.AddScoped<IVehicleCatalog, VehicleCatalog>();
        services.AddScoped<IServiceQuoter, ServiceQuoter>();
        return builder;
    }
}
