using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Identity.Application;

public static class IdentityErrors
{
    public static readonly Error MobileInvalid = new(
        "identity.mobile_invalid",
        ErrorType.Validation,
        new("Enter a valid Jordanian mobile number (07X XXX XXXX).", "أدخل رقم هاتف أردني صحيح (07X XXX XXXX)."));

    public static readonly Error OtpInvalid = new(
        "identity.otp_invalid",
        ErrorType.Validation,
        new("The verification code is incorrect.", "رمز التحقق غير صحيح."));

    public static readonly Error OtpExpired = new(
        "identity.otp_expired",
        ErrorType.Validation,
        new("The verification code has expired. Request a new one.", "انتهت صلاحية رمز التحقق. اطلب رمزاً جديداً."));

    public static readonly Error OtpAttemptsExceeded = new(
        "identity.otp_attempts_exceeded",
        ErrorType.TooManyRequests,
        new("Too many incorrect attempts. Request a new code.", "محاولات خاطئة كثيرة. اطلب رمزاً جديداً."));

    public static readonly Error OtpDeliveryFailed = new(
        "identity.otp_delivery_failed",
        ErrorType.Unavailable,
        new("We couldn't send the verification code. Please try again.", "تعذّر إرسال رمز التحقق. يرجى المحاولة مرة أخرى."));

    public static readonly Error AccountUnavailable = new(
        "identity.account_unavailable",
        ErrorType.Forbidden,
        new("This account can't sign in to this app.", "لا يمكن لهذا الحساب تسجيل الدخول إلى هذا التطبيق."));

    public static readonly Error SessionInvalid = new(
        "identity.session_invalid",
        ErrorType.Unauthorized,
        new("Your session has expired. Please sign in again.", "انتهت جلستك. يرجى تسجيل الدخول مرة أخرى."));

    public static Error OtpCooldown(TimeSpan retryAfter) => new(
        "identity.otp_cooldown",
        ErrorType.TooManyRequests,
        new("Please wait before requesting a new code.", "يرجى الانتظار قبل طلب رمز جديد."))
    {
        RetryAfter = retryAfter,
    };

    public static Error OtpHourlyLimit(TimeSpan retryAfter) => new(
        "identity.otp_hourly_limit",
        ErrorType.TooManyRequests,
        new("Too many code requests. Please try again later.", "طلبات رموز كثيرة جداً. يرجى المحاولة لاحقاً."))
    {
        RetryAfter = retryAfter,
    };
}
