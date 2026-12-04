using System.Globalization;
using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Payments.Application;

public static class PaymentErrors
{
    public static readonly Error BookingNotFound = new(
        "payments.booking_not_found", ErrorType.NotFound,
        new("The booking was not found.", "الحجز غير موجود."));

    public static readonly Error NotAnEmployee = new(
        "payments.not_an_employee", ErrorType.Forbidden,
        new("This account is not an active employee.", "هذا الحساب ليس حساب موظف نشط."));

    public static readonly Error NotCollectable = new(
        "payments.not_collectable", ErrorType.Conflict,
        new("Cash can be recorded once you have arrived at the customer.", "يمكن تسجيل الدفع النقدي بعد الوصول إلى العميل."));

    public static readonly Error AlreadyPaid = new(
        "payments.already_paid", ErrorType.Conflict,
        new("Payment for this booking is already recorded.", "تم تسجيل الدفع لهذا الحجز مسبقاً."));

    public static readonly Error NotFound = new(
        "payments.not_found", ErrorType.NotFound,
        new("The payment was not found.", "الدفعة غير موجودة."));

    public static readonly Error ReceiptNotFound = new(
        "payments.receipt_not_found", ErrorType.NotFound,
        new("No receipt yet: payment has not been recorded.", "لا يوجد إيصال بعد: لم يتم تسجيل الدفع."));

    public static readonly Error AlreadyVoided = new(
        "payments.already_voided", ErrorType.Conflict,
        new("This payment is already voided.", "تم إلغاء هذه الدفعة مسبقاً."));

    public static readonly Error ReasonRequired = new(
        "payments.reason_required", ErrorType.Validation,
        new("Please enter a reason (up to 300 characters).", "يرجى كتابة السبب (حتى 300 حرف)."));

    public static readonly Error IdempotencyKeyInvalid = new(
        "payments.idempotency_key_invalid", ErrorType.Validation,
        new("Idempotency-Key must be 1–100 characters.", "يجب أن يكون Idempotency-Key من 1 إلى 100 حرف."));

    public static readonly Error ConcurrentChange = new(
        "payments.concurrent_change", ErrorType.Conflict,
        new("The booking was changed at the same time. Refresh and try again.", "تم تعديل الحجز في نفس الوقت. حدّث وحاول مجدداً."));

    public static Error AmountMismatch(decimal due, string currency)
    {
        var amount = due.ToString("0.000", CultureInfo.InvariantCulture);
        return new Error(
            "payments.amount_mismatch", ErrorType.Validation,
            new($"The amount must be the full amount due: {amount} {currency}.", $"يجب أن يكون المبلغ كامل المبلغ المستحق: {amount} {currency}."));
    }
}
