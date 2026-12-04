using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Customers.Application;
using Najm.Modules.Customers.Infrastructure;

namespace Najm.Modules.Customers;

public static class CustomersModule
{
    public static IHostApplicationBuilder AddCustomersModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IModuleModelConfiguration, CustomersModelConfiguration>();
        builder.Services.AddScoped<CustomerProfileService>();
        builder.Services.AddScoped<AddressService>();
        builder.Services.AddScoped<VehicleService>();
        builder.Services.AddScoped<CustomerAccountService>();
        builder.Services.AddScoped<Contracts.ICustomerAssets, CustomerAssets>();
        return builder;
    }
}
