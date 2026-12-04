using Microsoft.Extensions.Logging;
using Najm.Modules.Communications.Domain;

namespace Najm.Modules.Communications.Infrastructure;

/// <param name="InvalidTokens">Device tokens the provider reported as no longer valid; they are removed.</param>
/// <param name="Permanent">Retrying cannot help (for example an invalid number).</param>
public sealed record SendResult(bool Success, string? ProviderReference = null, string? Error = null, bool Permanent = false, IReadOnlyList<string>? InvalidTokens = null)
{
    public static SendResult Ok(string? reference = null) => new(true, reference);

    public static SendResult Fail(string error, bool permanent = false) => new(false, Error: error, Permanent: permanent);
}

public sealed record PushMessage(IReadOnlyList<string> Tokens, string Title, string Body, IReadOnlyDictionary<string, string> Data);

/// <summary>Push notifications (FCM/APNs). Not registered when no provider is configured.</summary>
public interface IPushSender
{
    Task<SendResult> SendAsync(PushMessage message, CancellationToken ct);
}

/// <summary>WhatsApp or SMS text messages. One implementation per configured channel.</summary>
public interface ITextMessageSender
{
    NotificationChannel Channel { get; }

    Task<SendResult> SendAsync(string mobile, string text, string language, CancellationToken ct);
}

/// <summary>Development provider: logs instead of sending. Refused in Production.</summary>
internal sealed partial class LoggingPushSender(ILogger<LoggingPushSender> logger) : IPushSender
{
    public Task<SendResult> SendAsync(PushMessage message, CancellationToken ct)
    {
        LogPush(logger, message.Tokens.Count, message.Title);
        return Task.FromResult(SendResult.Ok("fake"));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fake push to {Devices} device(s): {Title}")]
    private static partial void LogPush(ILogger logger, int devices, string title);
}

/// <summary>Development provider for WhatsApp/SMS: logs instead of sending. Refused in Production.</summary>
internal sealed partial class LoggingTextMessageSender(NotificationChannel channel, ILogger<LoggingTextMessageSender> logger) : ITextMessageSender
{
    public NotificationChannel Channel => channel;

    public Task<SendResult> SendAsync(string mobile, string text, string language, CancellationToken ct)
    {
        LogMessage(logger, channel, language);
        return Task.FromResult(SendResult.Ok("fake"));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fake {Channel} message suppressed ({Language})")]
    private static partial void LogMessage(ILogger logger, NotificationChannel channel, string language);
}
