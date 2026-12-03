using Npgsql;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Identity.Domain;

namespace Najm.Modules.Identity.Application;

public sealed record OtpRequested(int ExpiresInSeconds, int ResendAfterSeconds);

public sealed record SignInOutcome(IssuedTokens Tokens, User User, bool IsNewUser);

/// <summary>
/// WhatsApp-OTP sign-in shared by all apps. Customers self-register on first verification;
/// employees and admins must already have an account (no public sign-up).
/// </summary>
public sealed partial class AuthService(
    NajmDbContext db,
    TimeProvider clock,
    IOptions<OtpOptions> otpOptions,
    IOtpCodeGenerator codeGenerator,
    IOtpSender otpSender,
    OtpHasher otpHasher,
    TokenIssuer tokenIssuer,
    ILogger<AuthService> logger)
{
    public async Task<Result<OtpRequested>> RequestOtpAsync(string mobileInput, ClientApp app, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(mobileInput, out var mobile))
        {
            return IdentityErrors.MobileInvalid;
        }

        var options = otpOptions.Value;
        var now = clock.GetUtcNow();
        var accepted = new OtpRequested(
            (int)options.Lifetime.TotalSeconds,
            (int)options.ResendCooldown.TotalSeconds);

        var user = await db.Set<User>().SingleOrDefaultAsync(u => u.MobileNumber == mobile, ct);
        if (!User.CanSignIn(user, app))
        {
            // Same response as a real send so the endpoint does not reveal which numbers have staff accounts.
            return accepted;
        }

        var windowStart = now.AddHours(-1);
        var recent = await db.Set<OtpChallenge>()
            .Where(c => c.MobileNumber == mobile && c.CreatedAt > windowStart)
            .Select(c => new { c.CreatedAt, c.DeliveryFailed })
            .ToListAsync(ct);

        var lastDelivered = recent.Where(c => !c.DeliveryFailed).Select(c => (DateTimeOffset?)c.CreatedAt).Max();
        if (lastDelivered is { } last && now - last < options.ResendCooldown)
        {
            return IdentityErrors.OtpCooldown(options.ResendCooldown - (now - last));
        }

        if (recent.Count >= options.MaxRequestsPerHour)
        {
            return IdentityErrors.OtpHourlyLimit(recent.Min(c => c.CreatedAt).AddHours(1) - now);
        }

        var code = codeGenerator.Generate(options.CodeLength);
        var challenge = OtpChallenge.Create(
            mobile, app, options.Provider, now, options.Lifetime, options.MaxAttempts,
            id => otpHasher.Hash(id, code));
        db.Add(challenge);
        await db.SaveChangesAsync(ct);

        OtpSendResult sendResult;
        try
        {
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar" ? "ar" : "en";
            sendResult = await otpSender.SendAsync(new OtpMessage(mobile, code, language), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogDeliveryException(logger, ex, challenge.Id);
            sendResult = new OtpSendResult(false);
        }

        if (!sendResult.Succeeded)
        {
            challenge.MarkDeliveryFailed(clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
            return IdentityErrors.OtpDeliveryFailed;
        }

        challenge.MarkSent(sendResult.ProviderReference);
        await db.SaveChangesAsync(ct);
        return accepted;
    }

    public async Task<Result<SignInOutcome>> VerifyOtpAsync(string mobileInput, string code, ClientApp app, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(mobileInput, out var mobile))
        {
            return IdentityErrors.MobileInvalid;
        }

        var now = clock.GetUtcNow();
        var challenge = await db.Set<OtpChallenge>()
            .Where(c => c.MobileNumber == mobile && c.ClientApp == app && c.ClosedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (challenge is null)
        {
            return IdentityErrors.OtpInvalid;
        }

        var outcome = challenge.RegisterAttempt(otpHasher.Matches(challenge.Id, code, challenge.CodeHash), now);
        if (outcome != OtpVerificationOutcome.Verified)
        {
            return await SaveAttemptAsync(outcome switch
            {
                OtpVerificationOutcome.Expired => IdentityErrors.OtpExpired,
                OtpVerificationOutcome.AttemptsExceeded => IdentityErrors.OtpAttemptsExceeded,
                _ => IdentityErrors.OtpInvalid,
            }, ct);
        }

        var user = await db.Set<User>().SingleOrDefaultAsync(u => u.MobileNumber == mobile, ct);
        if (!User.CanSignIn(user, app))
        {
            return await SaveAttemptAsync(IdentityErrors.AccountUnavailable, ct);
        }

        var isNewUser = false;
        if (user is null)
        {
            user = User.Create(mobile, UserRole.Customer, now);
            db.Add(user);
            isNewUser = true;
        }

        var tokens = tokenIssuer.Issue(user, app, now);
        db.Add(tokens.Session);

        try
        {
            // Challenge consumption, user creation and session creation commit atomically.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request consumed or exhausted this challenge first.
            return IdentityErrors.OtpInvalid;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ix_users_mobile_number" })
        {
            // A concurrent verification of the same challenge created the user first (EF may write the user
            // before the challenge update, so this can surface instead of the concurrency conflict).
            return IdentityErrors.OtpInvalid;
        }

        return new SignInOutcome(tokens, user, isNewUser);
    }

    public async Task<Result<SignInOutcome>> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = TokenIssuer.HashRefreshToken(refreshToken);
        var session = await db.Set<RefreshSession>().SingleOrDefaultAsync(s => s.TokenHash == hash, ct);
        if (session is null)
        {
            return IdentityErrors.SessionInvalid;
        }

        if (session.RevokedAt is not null)
        {
            if (session.RevokedReason == SessionRevocationReason.Rotated)
            {
                // A rotated token was presented again: treat as theft and end all of the user's sessions.
                await db.Set<RefreshSession>()
                    .Where(s => s.UserId == session.UserId && s.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.RevokedAt, now)
                        .SetProperty(x => x.RevokedReason, SessionRevocationReason.ReuseDetected), ct);
                LogRefreshReuse(logger, session.UserId);
            }

            return IdentityErrors.SessionInvalid;
        }

        if (!session.IsActive(now))
        {
            return IdentityErrors.SessionInvalid;
        }

        var user = await db.Set<User>().SingleOrDefaultAsync(u => u.Id == session.UserId, ct);
        if (user is null || !User.CanSignIn(user, session.ClientApp))
        {
            session.Revoke(now, SessionRevocationReason.AccountUnavailable);
            await db.SaveChangesAsync(ct);
            return IdentityErrors.SessionInvalid;
        }

        var tokens = tokenIssuer.Issue(user, session.ClientApp, now);
        session.Revoke(now, SessionRevocationReason.Rotated, tokens.Session.Id);
        db.Add(tokens.Session);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return IdentityErrors.SessionInvalid;
        }

        return new SignInOutcome(tokens, user, false);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = TokenIssuer.HashRefreshToken(refreshToken);
        var session = await db.Set<RefreshSession>().SingleOrDefaultAsync(s => s.TokenHash == hash, ct);
        if (session is null || session.RevokedAt is not null)
        {
            return;
        }

        session.Revoke(now, SessionRevocationReason.LoggedOut);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Already rotated/revoked concurrently; logout is idempotent.
        }
    }

    private async Task<Error> SaveAttemptAsync(Error error, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A concurrent attempt updated the challenge; the caller still gets a failure.
        }

        return error;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "OTP delivery threw for challenge {ChallengeId}")]
    private static partial void LogDeliveryException(ILogger logger, Exception exception, Guid challengeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token reuse detected for user {UserId}; all sessions revoked")]
    private static partial void LogRefreshReuse(ILogger logger, Guid userId);
}
