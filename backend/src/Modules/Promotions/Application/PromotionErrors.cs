using System.Globalization;
using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Promotions.Application;

public static class PromotionErrors
{
    public static readonly Error CouponInvalid = new(
        "promotions.coupon_invalid", ErrorType.Validation,
        new("This coupon code is not valid.", "رمز الخصم غير صالح."));

    public static readonly Error CouponExpired = new(
        "promotions.coupon_expired", ErrorType.Validation,
        new("This coupon is not valid at this time.", "رمز الخصم غير صالح في هذا الوقت."));

    public static readonly Error CouponUsedUp = new(
        "promotions.coupon_used_up", ErrorType.Conflict,
        new("This coupon has reached its usage limit.", "وصل رمز الخصم إلى الحد الأقصى للاستخدام."));

    public static readonly Error CouponAlreadyUsed = new(
        "promotions.coupon_already_used", ErrorType.Conflict,
        new("You have already used this coupon.", "لقد استخدمت رمز الخصم هذا من قبل."));

    public static readonly Error FirstBookingOnly = new(
        "promotions.coupon_first_booking_only", ErrorType.Validation,
        new("This coupon is for first bookings only.", "رمز الخصم هذا للحجز الأول فقط."));

    public static Error MinSubtotal(decimal min) => new(
        "promotions.coupon_min_amount", ErrorType.Validation,
        new(
            string.Create(CultureInfo.InvariantCulture, $"This coupon needs an order of at least {min:0.000} JOD."),
            string.Create(CultureInfo.InvariantCulture, $"يتطلب رمز الخصم طلباً بقيمة {min:0.000} دينار على الأقل.")));

    public static readonly Error CodeInvalid = new(
        "promotions.code_invalid", ErrorType.Validation,
        new("Codes are 3–20 characters: letters A–Z, digits and '-'.", "يتكون الرمز من 3 إلى 20 خانة: أحرف إنجليزية وأرقام و'-'."));

    public static readonly Error CodeTaken = new(
        "promotions.code_taken", ErrorType.Conflict,
        new("Another coupon already uses this code.", "يوجد رمز خصم آخر بنفس الرمز."));

    public static readonly Error ValuesInvalid = new(
        "promotions.values_invalid", ErrorType.Validation,
        new(
            "Check the discount (1–100% or up to 1000 JOD), limits (at least 1) and dates (end after start).",
            "تحقق من قيمة الخصم (1–100% أو حتى 1000 دينار) والحدود (1 على الأقل) والتواريخ (النهاية بعد البداية)."));

    public static readonly Error NotFound = new(
        "promotions.not_found", ErrorType.NotFound,
        new("The coupon was not found.", "رمز الخصم غير موجود."));

    public static readonly Error ConcurrentChange = new(
        "promotions.concurrent_change", ErrorType.Conflict,
        new("The coupon was changed by someone else. Reload and try again.", "تم تعديل رمز الخصم من شخص آخر. أعد التحميل وحاول مجدداً."));
}
