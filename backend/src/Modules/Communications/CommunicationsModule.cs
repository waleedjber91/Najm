using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Najm.BuildingBlocks.Infrastructure.Jobs;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Communications.Application;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;
using Najm.Modules.Communications.Infrastructure;

namespace Najm.Modules.Communications;

/// <summary>
/// Notifications (in-app, push, WhatsApp, SMS), templates, reminders settings and the Contact Us page.
/// Providers: <c>Notifications:Push:Provider</c>, <c>Notifications:WhatsApp:Provider</c>, <c>Notifications:Sms:Provider</c>
/// = <c>None</c> (default) or <c>Fake</c> (logs only; refused in Production). Real adapters plug in behind
/// <see cref="IPushSender"/> / <see cref="ITextMessageSender"/> once credentials exist.
/// </summary>
public static class CommunicationsModule
{
    public static IHostApplicationBuilder AddCommunicationsModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        var config = builder.Configuration;
        services.AddSingleton<IModuleModelConfiguration, CommunicationsModelConfiguration>();
        services.AddScoped<Notifier>();
        services.AddScoped<INotifier>(sp => sp.GetRequiredService<Notifier>());
        services.AddScoped<IReminderSchedule>(sp => sp.GetRequiredService<Notifier>());
        services.AddScoped<TemplateService>();
        services.AddScoped<InboxService>();
        services.AddScoped<CommunicationSettingsService>();
        services.AddScoped<NotificationDispatcher>(sp => new NotificationDispatcher(
            sp.GetRequiredService<NajmDbContext>(),
            sp.GetRequiredService<TemplateService>(),
            sp.GetRequiredService<Customers.Contracts.ICustomerAssets>(),
            sp.GetRequiredService<Identity.Contracts.IUserDirectory>(),
            sp.GetServices<ITextMessageSender>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetService<IPushSender>()));
        services.AddSingleton(new ChannelStatus(
            Provider(config, "Push") != "None",
            Provider(config, "WhatsApp") != "None",
            Provider(config, "Sms") != "None"));

        switch (Provider(config, "Push"))
        {
            case "None":
                break;
            case "Fake":
                RefuseInProduction(builder.Environment, "Push");
                services.AddSingleton<IPushSender, LoggingPushSender>();
                break;
            case var other:
                throw Unsupported("Push", other);
        }

        foreach (var channel in new[] { NotificationChannel.WhatsApp, NotificationChannel.Sms })
        {
            switch (Provider(config, channel.ToString()))
            {
                case "None":
                    break;
                case "Fake":
                    RefuseInProduction(builder.Environment, channel.ToString());
                    services.AddSingleton<ITextMessageSender>(sp =>
                        new LoggingTextMessageSender(channel, sp.GetRequiredService<ILogger<LoggingTextMessageSender>>()));
                    break;
                case var other:
                    throw Unsupported(channel.ToString(), other);
            }
        }

        if (config.GetValue("Notifications:Dispatcher:Enabled", true))
        {
            services.AddPeriodicJob<NotificationDispatcher>(TimeSpan.FromSeconds(config.GetValue("Notifications:Dispatcher:IntervalSeconds", 5)));
        }

        return builder;
    }

    private static string Provider(IConfiguration config, string channel) => config[$"Notifications:{channel}:Provider"] is { Length: > 0 } p ? p : "None";

    private static void RefuseInProduction(IHostEnvironment environment, string channel)
    {
        if (environment.IsProduction())
        {
            throw new InvalidOperationException($"The Fake {channel} provider cannot be used in Production.");
        }
    }

    private static InvalidOperationException Unsupported(string channel, string provider) => new(
        $"Unsupported {channel} provider '{provider}'. Use \"None\" or \"Fake\"; real adapters are added when provider credentials are available.");
}

/// <summary>Which external channels have a provider configured (shown to admins).</summary>
public sealed record ChannelStatus(bool Push, bool WhatsApp, bool Sms);
