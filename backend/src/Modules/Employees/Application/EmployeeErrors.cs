using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Employees.Application;

public static class EmployeeErrors
{
    public const int MaxShiftHours = 16;

    public static readonly Error NotFound = new(
        "employees.not_found", ErrorType.NotFound,
        new("The employee was not found.", "الموظف غير موجود."));

    public static readonly Error NameInvalid = new(
        "employees.name_invalid", ErrorType.Validation,
        new("Full name is required (up to 100 characters).", "الاسم الكامل مطلوب (حتى 100 حرف)."));

    public static readonly Error CodeInvalid = new(
        "employees.code_invalid", ErrorType.Validation,
        new("Employee code is required: up to 20 letters, digits or dashes.", "رمز الموظف مطلوب: حتى 20 حرفاً أو رقماً أو شرطة."));

    public static readonly Error CodeDuplicate = new(
        "employees.code_duplicate", ErrorType.Conflict,
        new("Another employee already uses this code.", "يستخدم موظف آخر هذا الرمز."));

    public static readonly Error EmployeeInactive = new(
        "employees.inactive", ErrorType.Validation,
        new("The employee is inactive.", "الموظف غير نشط."));

    public static readonly Error ShiftNotFound = new(
        "employees.shift_not_found", ErrorType.NotFound,
        new("The shift was not found.", "المناوبة غير موجودة."));

    public static readonly Error ShiftInvalid = new(
        "employees.shift_invalid", ErrorType.Validation,
        new($"A shift must end after it starts and last at most {MaxShiftHours} hours.",
            $"يجب أن تنتهي المناوبة بعد بدايتها وألا تتجاوز {MaxShiftHours} ساعة."));

    public static readonly Error ShiftOverlap = new(
        "employees.shift_overlap", ErrorType.Conflict,
        new("This shift overlaps another shift of the same employee.", "تتداخل هذه المناوبة مع مناوبة أخرى لنفس الموظف."));

    public static readonly Error UnavailabilityNotFound = new(
        "employees.unavailability_not_found", ErrorType.NotFound,
        new("The unavailability period was not found.", "فترة عدم التوفر غير موجودة."));

    public static readonly Error UnavailabilityInvalid = new(
        "employees.unavailability_invalid", ErrorType.Validation,
        new("The period must end after it starts (max 90 days) and have a reason (up to 200 characters).",
            "يجب أن تنتهي الفترة بعد بدايتها (90 يوماً كحد أقصى) وأن يكون لها سبب (حتى 200 حرف)."));

    public static readonly Error AttendanceInvalid = new(
        "employees.attendance_invalid", ErrorType.Validation,
        new("Check the attendance: actual times only for present/late, within 6 hours of the shift, not in the future, and the end after the start.",
            "تحقق من الحضور: الأوقات الفعلية للحاضر أو المتأخر فقط، وضمن 6 ساعات من المناوبة، وليست في المستقبل، والنهاية بعد البداية."));

    public static readonly Error AttendanceNotStarted = new(
        "employees.attendance_not_started", ErrorType.Validation,
        new("The shift has not started yet. Only an excused absence can be recorded in advance.",
            "لم تبدأ المناوبة بعد. يمكن تسجيل الغياب بعذر فقط مسبقاً."));

    public static readonly Error AdjustmentReasonRequired = new(
        "employees.adjustment_reason_required", ErrorType.Validation,
        new("Changing recorded attendance needs a reason (up to 200 characters).", "تعديل الحضور المسجل يتطلب ذكر السبب (حتى 200 حرف)."));

    public static readonly Error ShiftCancelled = new(
        "employees.shift_cancelled", ErrorType.Conflict,
        new("Attendance cannot be recorded for a cancelled shift.", "لا يمكن تسجيل الحضور لمناوبة ملغاة."));

    public static readonly Error ConcurrentChange = new(
        "employees.concurrent_change", ErrorType.Conflict,
        new("Someone else changed this at the same time. Reload and try again.", "قام شخص آخر بالتعديل في نفس الوقت. أعد التحميل وحاول مرة أخرى."));
}
