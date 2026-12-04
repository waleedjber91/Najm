using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Jobs;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Api;
using Najm.Modules.Bookings.Application;
using Najm.Modules.Bookings.Contracts;
using Najm.Modules.Bookings.Infrastructure;
using Najm.Modules.Employees.Contracts;

namespace Najm.Modules.Bookings;

public static class BookingsModule
{
    public static IHostApplicationBuilder AddBookingsModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton<IModuleModelConfiguration, BookingsModelConfiguration>();
        services.AddScoped<BookingService>();
        services.AddScoped<BookingQueries>();
        services.AddScoped<BookingMapper>();
        services.AddScoped<IRosterChangeHandler, RosterChangeHandler>();
        services.AddScoped<JobService>();
        services.AddScoped<ServiceSettingsService>();
        services.AddScoped<IBookingPayments, BookingPayments>();
        services.AddScoped<BookingNotifications>();
        services.AddScoped<RatingService>();
        services.AddScoped<BookingReminderJob>();
        if (builder.Configuration.GetValue("Notifications:Reminders:Enabled", true))
        {
            services.AddPeriodicJob<BookingReminderJob>(TimeSpan.FromMinutes(1));
        }

        return builder;
    }
}
