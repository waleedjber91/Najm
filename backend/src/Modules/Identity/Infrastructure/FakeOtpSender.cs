using Microsoft.Extensions.Logging;
using Najm.Modules.Identity.Application;

namespace Najm.Modules.Identity.Infrastructure;

/// <summary>
/// Development/testing OTP provider: sends nothing. The accepted code is the configured
/// <c>Identity:Otp:FakeCode</c>. The code is deliberately never logged.
/// </summary>
internal sealed partial class FakeOtpSender(ILogger<FakeOtpSender> logger) : IOtpSender
{
    public Task<OtpSendResult> SendAsync(OtpMessage message, CancellationToken cancellationToken)
    {
        LogSuppressed(logger, message.Language);
        return Task.FromResult(new OtpSendResult(true, "fake"));
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Fake OTP provider: message suppressed ({Language}); use the configured Identity:Otp:FakeCode")]
    private static partial void LogSuppressed(ILogger logger, string language);
}
