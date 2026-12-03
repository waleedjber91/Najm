using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Scheduling.Application;

public static class SchedulingErrors
{
    public static readonly Error LocationInvalid = new(
        "scheduling.location_invalid", ErrorType.Validation,
        new("The location is not valid.", "الموقع غير صالح."));

    public static readonly Error LocationNotCovered = new(
        "scheduling.location_not_covered", ErrorType.Validation,
        new("We don't serve this location yet.", "لا نخدم هذا الموقع حالياً."));

    public static readonly Error DateOutOfRange = new(
        "scheduling.date_out_of_range", ErrorType.Validation,
        new("Choose a date from today up to the booking horizon.", "اختر تاريخاً من اليوم وحتى آخر يوم متاح للحجز."));

    public static readonly Error SlotUnavailable = new(
        "scheduling.slot_unavailable", ErrorType.Conflict,
        new("This time is no longer available. Please choose another time.", "هذا الموعد لم يعد متاحاً. يرجى اختيار موعد آخر."));

    public static readonly Error DurationInvalid = new(
        "scheduling.duration_invalid", ErrorType.Validation,
        new("The service duration is not valid.", "مدة الخدمة غير صالحة."));

    public static readonly Error SettingsInvalid = new(
        "scheduling.settings_invalid", ErrorType.Validation,
        new("Check the scheduling settings: every weekday once, opening before closing, and values within the allowed ranges.",
            "تحقق من إعدادات المواعيد: كل يوم مرة واحدة، والافتتاح قبل الإغلاق، والقيم ضمن الحدود المسموحة."));

    public static readonly Error ClosureInvalid = new(
        "scheduling.closure_invalid", ErrorType.Validation,
        new("The closure must end on or after its start date (max 366 days) and have a reason (up to 200 characters).",
            "يجب أن ينتهي الإغلاق في تاريخ البداية أو بعده (366 يوماً كحد أقصى) وأن يكون له سبب (حتى 200 حرف)."));

    public static readonly Error ClosureNotFound = new(
        "scheduling.closure_not_found", ErrorType.NotFound,
        new("The closure was not found.", "الإغلاق غير موجود."));
}
