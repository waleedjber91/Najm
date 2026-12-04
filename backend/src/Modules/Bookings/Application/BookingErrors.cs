using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Bookings.Application;

public static class BookingErrors
{
    public const int MaxItems = 5;

    public static readonly Error NotFound = new(
        "bookings.not_found", ErrorType.NotFound,
        new("The booking was not found.", "الحجز غير موجود."));

    public static readonly Error ItemsInvalid = new(
        "bookings.items_invalid", ErrorType.Validation,
        new($"Choose 1 to {MaxItems} different vehicles.", $"اختر من 1 إلى {MaxItems} مركبات مختلفة."));

    public static readonly Error VehicleNotFound = new(
        "bookings.vehicle_not_found", ErrorType.Validation,
        new("One of the selected vehicles was not found in your account.", "إحدى المركبات المختارة غير موجودة في حسابك."));

    public static readonly Error AddressNotFound = new(
        "bookings.address_not_found", ErrorType.Validation,
        new("The selected address was not found.", "العنوان المختار غير موجود."));

    public static readonly Error LocationRequired = new(
        "bookings.location_required", ErrorType.Validation,
        new("Choose a saved address or a location on the map.", "اختر عنواناً محفوظاً أو موقعاً على الخريطة."));

    public static readonly Error LocationNotCovered = new(
        "bookings.location_not_covered", ErrorType.Validation,
        new("We don't serve this location yet.", "لا نخدم هذا الموقع حالياً."));

    public static readonly Error NotesTooLong = new(
        "bookings.notes_too_long", ErrorType.Validation,
        new("Notes can be up to 500 characters.", "يمكن أن تصل الملاحظات إلى 500 حرف."));

    public static readonly Error IdempotencyKeyInvalid = new(
        "bookings.idempotency_key_invalid", ErrorType.Validation,
        new("Idempotency-Key must be 1–100 characters.", "يجب أن يكون Idempotency-Key من 1 إلى 100 حرف."));

    public static readonly Error SlotUnavailable = new(
        "bookings.slot_unavailable", ErrorType.Conflict,
        new("This time is no longer available. Please choose another slot.", "هذا الموعد لم يعد متاحاً. يرجى اختيار موعد آخر."));

    public static readonly Error NotChangeable = new(
        "bookings.not_changeable", ErrorType.Conflict,
        new("This booking can no longer be changed.", "لم يعد بالإمكان تعديل هذا الحجز."));

    public static readonly Error EmployeeCannotTake = new(
        "bookings.employee_cannot_take", ErrorType.Conflict,
        new(
            "This employee can't take the job at that time (shift, other jobs or travel time).",
            "لا يستطيع هذا الموظف تنفيذ العمل في هذا الوقت (المناوبة أو أعمال أخرى أو وقت التنقل)."));

    public static readonly Error EmployeeNotFound = new(
        "bookings.employee_not_found", ErrorType.Validation,
        new("The employee was not found or is inactive.", "الموظف غير موجود أو غير نشط."));

    public static readonly Error ConcurrentChange = new(
        "bookings.concurrent_change", ErrorType.Conflict,
        new("The booking was changed by someone else. Reload and try again.", "تم تعديل الحجز من قبل شخص آخر. أعد التحميل وحاول مجدداً."));

    public static readonly Error ReasonTooLong = new(
        "bookings.reason_too_long", ErrorType.Validation,
        new("The reason can be up to 300 characters.", "يمكن أن يصل السبب إلى 300 حرف."));

    /// <summary>Inside the customer self-service cutoff (default 2 hours before the appointment).</summary>
    public static Error ChangeWindowClosed(TimeSpan cutoff)
    {
        var hours = cutoff.TotalHours.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        return new Error(
            "bookings.change_window_closed",
            ErrorType.Conflict,
            new(
                $"Bookings can be changed in the app up to {hours} hours before the appointment. Please contact us.",
                $"يمكن تعديل الحجز عبر التطبيق حتى {hours} ساعة قبل الموعد. يرجى التواصل معنا."));
    }

    /// <summary>One vehicle of a multi-vehicle request could not be scheduled; nothing was booked.</summary>
    public static Error ItemUnavailable(int index, string plateNumber) => new(
        "bookings.item_unavailable",
        ErrorType.Conflict,
        new(
            $"Vehicle {index + 1} ({plateNumber}): the selected time is no longer available. Nothing was booked; please choose another slot.",
            $"المركبة {index + 1} ({plateNumber}): الموعد المختار لم يعد متاحاً. لم يتم حجز أي شيء؛ يرجى اختيار موعد آخر."));

    public static readonly Error RatingInvalid = new(
        "bookings.rating_invalid",
        ErrorType.Validation,
        new("Choose 1 to 5 stars; comments can be up to 500 characters.", "اختر من 1 إلى 5 نجوم؛ التعليق حتى 500 حرف."));

    public static readonly Error RatingNotAllowed = new(
        "bookings.rating_not_allowed",
        ErrorType.Conflict,
        new("Bookings can be rated within 30 days after the service is completed.", "يمكن تقييم الحجز خلال 30 يوماً من اكتمال الخدمة."));

    public static readonly Error AlreadyRated = new(
        "bookings.already_rated",
        ErrorType.Conflict,
        new("This booking has already been rated.", "تم تقييم هذا الحجز من قبل."));

    public static readonly Error RatingNotFound = new(
        "bookings.rating_not_found",
        ErrorType.NotFound,
        new("This booking has not been rated yet.", "لم يتم تقييم هذا الحجز بعد."));
}
