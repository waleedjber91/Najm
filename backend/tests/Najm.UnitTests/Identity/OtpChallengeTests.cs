using Najm.Modules.Identity.Domain;

namespace Najm.UnitTests.Identity;

public class OtpChallengeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private static OtpChallenge NewChallenge(int maxAttempts = 3) => OtpChallenge.Create(
        "+962791234567", ClientApp.Customer, "Fake", Now, TimeSpan.FromMinutes(5), maxAttempts, _ => "HASH");

    [Fact]
    public void Correct_code_verifies_and_closes_challenge()
    {
        var challenge = NewChallenge();

        Assert.Equal(OtpVerificationOutcome.Verified, challenge.RegisterAttempt(true, Now.AddMinutes(1)));
        Assert.NotNull(challenge.VerifiedAt);
        Assert.NotNull(challenge.ClosedAt);
    }

    [Fact]
    public void Closed_challenge_cannot_be_reused()
    {
        var challenge = NewChallenge();
        challenge.RegisterAttempt(true, Now);

        Assert.Equal(OtpVerificationOutcome.Invalid, challenge.RegisterAttempt(true, Now));
    }

    [Fact]
    public void Expired_challenge_is_rejected_even_with_correct_code()
    {
        var challenge = NewChallenge();

        Assert.Equal(OtpVerificationOutcome.Expired, challenge.RegisterAttempt(true, Now.AddMinutes(5)));
        Assert.Null(challenge.VerifiedAt);
    }

    [Fact]
    public void Challenge_locks_after_max_wrong_attempts()
    {
        var challenge = NewChallenge(maxAttempts: 3);

        Assert.Equal(OtpVerificationOutcome.Invalid, challenge.RegisterAttempt(false, Now));
        Assert.Equal(OtpVerificationOutcome.Invalid, challenge.RegisterAttempt(false, Now));
        Assert.Equal(OtpVerificationOutcome.AttemptsExceeded, challenge.RegisterAttempt(false, Now));

        // Even the correct code is now refused.
        Assert.Equal(OtpVerificationOutcome.Invalid, challenge.RegisterAttempt(true, Now));
        Assert.Equal(3, challenge.AttemptCount);
    }
}
