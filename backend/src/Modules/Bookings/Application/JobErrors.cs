using System.Globalization;
using Najm.BuildingBlocks.Domain;
using Najm.Modules.Bookings.Domain;

namespace Najm.Modules.Bookings.Application;

/// <summary>Errors of the employee's on-site workflow (codes are stable; titles are shown to the employee).</summary>
public static class JobErrors
{
    public static readonly Error NotAnEmployee = new(
        "bookings.not_an_employee", ErrorType.Forbidden,
        new("This account is not an active employee.", "هذا الحساب ليس حساب موظف نشط."));

    public static readonly Error StepNotAllowed = new(
        "bookings.step_not_allowed", ErrorType.Conflict,
        new("This step is not possible for the job's current status. Refresh the job.", "لا يمكن تنفيذ هذه الخطوة في حالة العمل الحالية. حدّث بيانات العمل."));

    public static readonly Error NeedsAttention = new(
        "bookings.job_needs_attention", ErrorType.Conflict,
        new("This job is being re-planned by operations. Please contact them.", "يتم إعادة جدولة هذا العمل من قبل العمليات. يرجى التواصل معهم."));

    public static readonly Error AnotherJobActive = new(
        "bookings.another_job_active", ErrorType.Conflict,
        new("Finish your current job before starting another one.", "أنهِ عملك الحالي قبل بدء عمل آخر."));

    public static readonly Error LocationRequired = new(
        "bookings.gps_required", ErrorType.Validation,
        new("Your location is needed. Turn on location services and try again.", "نحتاج إلى موقعك. فعّل خدمات الموقع وحاول مجدداً."));

    public static readonly Error ReasonRequired = new(
        "bookings.reason_required", ErrorType.Validation,
        new("Please enter a reason (up to 300 characters).", "يرجى كتابة السبب (حتى 300 حرف)."));

    public static readonly Error PhotoInvalid = new(
        "bookings.photo_invalid", ErrorType.Validation,
        new("The photo must be a JPEG, PNG, HEIC or WebP image.", "يجب أن تكون الصورة بصيغة JPEG أو PNG أو HEIC أو WebP."));

    public static readonly Error PhotoStageClosed = new(
        "bookings.photo_stage_closed", ErrorType.Conflict,
        new(
            "Before photos are taken after arriving and before starting; after photos while the service is in progress.",
            "تُلتقط صور ما قبل الخدمة بعد الوصول وقبل البدء، وصور ما بعد الخدمة أثناء تنفيذها."));

    public static readonly Error PhotoNotFound = new(
        "bookings.photo_not_found", ErrorType.NotFound,
        new("The photo was not found.", "الصورة غير موجودة."));

    public static readonly Error SettingsInvalid = new(
        "bookings.service_settings_invalid", ErrorType.Validation,
        new("One or more service settings are out of range.", "بعض إعدادات الخدمة خارج النطاق المسموح."));

    public static Error TooEarly(string localTime) => new(
        "bookings.too_early", ErrorType.Conflict,
        new($"You can set off from {localTime}.", $"يمكنك الانطلاق ابتداءً من {localTime}."));

    public static Error GpsInaccurate(double accuracy, int limit) => new(
        "bookings.gps_inaccurate", ErrorType.Validation,
        new(
            $"Your location is not precise enough ({Meters(accuracy)} m; up to {limit} m is needed). Move to open sky and try again, or ask operations to confirm your arrival.",
            $"دقة موقعك غير كافية ({Meters(accuracy)} م؛ المطلوب {limit} م أو أقل). انتقل إلى مكان مكشوف وحاول مجدداً، أو اطلب من العمليات تأكيد وصولك."));

    public static Error TooFar(double distance, int limit) => new(
        "bookings.too_far", ErrorType.Validation,
        new(
            $"You are {Meters(distance)} m from the customer's location (must be within {limit} m). Try again when you are there, or ask operations to confirm your arrival.",
            $"أنت على بعد {Meters(distance)} م من موقع العميل (يجب أن تكون ضمن {limit} م). حاول مجدداً عند وصولك، أو اطلب من العمليات تأكيد وصولك."));

    public static Error PhotosMissing(PhotoKind kind, int required, int taken) => new(
        "bookings.photos_missing", ErrorType.Conflict,
        kind == PhotoKind.Before
            ? new($"Take at least {required} before-service photos first ({taken} so far).", $"التقط {required} صور على الأقل قبل الخدمة أولاً (تم التقاط {taken}).")
            : new($"Take at least {required} after-service photos first ({taken} so far).", $"التقط {required} صور على الأقل بعد الخدمة أولاً (تم التقاط {taken})."));

    public static Error PhotoTooLarge(int maxMb) => new(
        "bookings.photo_too_large", ErrorType.Validation,
        new($"The photo is larger than {maxMb} MB.", $"حجم الصورة أكبر من {maxMb} ميغابايت."));

    public static Error PhotoLimit(int max) => new(
        "bookings.photo_limit", ErrorType.Conflict,
        new($"Up to {max} photos of each kind. Delete one to add another.", $"الحد الأقصى {max} صور من كل نوع. احذف صورة لإضافة أخرى."));

    private static string Meters(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);
}
