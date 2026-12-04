using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Identity.Application;
using Najm.Modules.Identity.Domain;

namespace Najm.Modules.Identity.Api;

public sealed record OtpRequestBody([Required] string Mobile, ClientApp App = ClientApp.Customer);

public sealed record OtpRequestResponse(int ExpiresInSeconds, int ResendAfterSeconds);

public sealed record OtpVerifyBody([Required] string Mobile, [Required] string Code, ClientApp App = ClientApp.Customer);

public sealed record RefreshBody([Required] string RefreshToken);

public sealed record AuthUserResponse(Guid Id, string Mobile, string Role, bool IsNewUser);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    AuthUserResponse User);

/// <summary>
/// WhatsApp OTP sign-in for all apps. <c>app</c> selects which account type may sign in:
/// <c>Customer</c> (self-registers), <c>Employee</c> or <c>Admin</c> (accounts created by an admin).
/// </summary>
[Route("api/v1/auth")]
[EnableRateLimiting(IdentityModule.AuthRateLimitPolicy)]
[Tags("Auth")]
public sealed class AuthController(AuthService auth) : ApiControllerBase
{
    /// <summary>Send a verification code to a Jordanian mobile number.</summary>
    [HttpPost("otp/request")]
    [ProducesResponseType<OtpRequestResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RequestOtp(OtpRequestBody body, CancellationToken ct)
    {
        var result = await auth.RequestOtpAsync(body.Mobile, body.App, ct);
        return result.IsSuccess
            ? Accepted(new OtpRequestResponse(result.Value.ExpiresInSeconds, result.Value.ResendAfterSeconds))
            : Failure(result.Error);
    }

    /// <summary>Verify the code and sign in. Creates the customer account on first sign-in.</summary>
    [HttpPost("otp/verify")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> VerifyOtp(OtpVerifyBody body, CancellationToken ct)
    {
        var result = await auth.VerifyOtpAsync(body.Mobile, body.Code, body.App, ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    /// <summary>Exchange a refresh token for new tokens. The old refresh token stops working.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh(RefreshBody body, CancellationToken ct)
    {
        var result = await auth.RefreshAsync(body.RefreshToken, ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    /// <summary>End the session for this refresh token. Always succeeds.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(RefreshBody body, CancellationToken ct)
    {
        await auth.LogoutAsync(body.RefreshToken, ct);
        return NoContent();
    }

    private static AuthResponse ToResponse(SignInOutcome result) => new(
        result.Tokens.AccessToken,
        result.Tokens.AccessTokenExpiresAt,
        result.Tokens.RefreshToken,
        result.Tokens.RefreshTokenExpiresAt,
        new AuthUserResponse(result.User.Id, result.User.MobileNumber, result.User.RoleName, result.IsNewUser));
}
