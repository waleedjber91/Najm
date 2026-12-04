using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Communications.Application;

public static class CommunicationErrors
{
    public static readonly Error NotificationNotFound = new(
        "communications.notification_not_found", ErrorType.NotFound,
        new("The notification was not found.", "الإشعار غير موجود."));

    public static readonly Error EventNotFound = new(
        "communications.event_not_found", ErrorType.NotFound,
        new("Unknown notification event.", "نوع الإشعار غير معروف."));

    public static readonly Error TemplateInvalid = new(
        "communications.template_invalid", ErrorType.Validation,
        new(
            "Title (up to 100 characters) and text (up to 500) are required in English and Arabic, using only this event's placeholders.",
            "العنوان (حتى 100 حرف) والنص (حتى 500 حرف) مطلوبان بالعربية والإنجليزية، باستخدام متغيرات هذا الإشعار فقط."));

    public static readonly Error DeviceInvalid = new(
        "communications.device_invalid", ErrorType.Validation,
        new("A device token and platform (ios, android) are required.", "رمز الجهاز ونوع النظام (ios أو android) مطلوبان."));

    public static readonly Error SettingsInvalid = new(
        "communications.settings_invalid", ErrorType.Validation,
        new("Reminder times must be between 0 (off) and 10080 minutes.", "يجب أن تكون أوقات التذكير بين 0 (إيقاف) و10080 دقيقة."));

    public static readonly Error ContactInvalid = new(
        "communications.contact_invalid", ErrorType.Validation,
        new("Check the contact details: phone numbers in international format, a valid email and https website.", "تحقق من بيانات التواصل: أرقام الهواتف بالصيغة الدولية، وبريد إلكتروني صحيح، وموقع يبدأ بـ https."));
}
