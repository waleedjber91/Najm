using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Administration.Api;
using Najm.Modules.Administration.Application;
using Najm.Modules.Administration.Infrastructure;

namespace Najm.Modules.Administration;

public static class AdministrationModule
{
    /// <summary>Audit log (recorded for every admin write by a global MVC filter) and branding settings.</summary>
    public static IHostApplicationBuilder AddAdministrationModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IModuleModelConfiguration, AdministrationModelConfiguration>();
        builder.Services.AddScoped<AuditQueries>();
        builder.Services.AddScoped<BrandingService>();
        builder.Services.AddScoped<AuditActionFilter>();
        builder.Services.Configure<MvcOptions>(options => options.Filters.AddService<AuditActionFilter>());
        return builder;
    }
}
