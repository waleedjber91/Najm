using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Promotions.Application;
using Najm.Modules.Promotions.Contracts;
using Najm.Modules.Promotions.Infrastructure;

namespace Najm.Modules.Promotions;

public static class PromotionsModule
{
    public static IHostApplicationBuilder AddPromotionsModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IModuleModelConfiguration, PromotionsModelConfiguration>();
        builder.Services.AddScoped<CouponService>();
        builder.Services.AddScoped<ICoupons>(sp => sp.GetRequiredService<CouponService>());
        return builder;
    }
}
