using System.Text.RegularExpressions;
using Najm.BuildingBlocks.Domain;
using Najm.Modules.Communications.Contracts;

namespace Najm.Modules.Communications.Domain;

/// <summary>An event that sends a notification, with its built-in (default) template.</summary>
public sealed record NotificationEventDefinition(
    string Key,
    NotificationAudience Audience,
    IReadOnlyList<string> Placeholders,
    LocalizedText Title,
    LocalizedText Body,
    bool WhatsApp);

/// <summary>The events the platform sends. Admins can change the texts and channels of each one.</summary>
public static class NotificationEvents
{
    public const string BookingConfirmed = "booking.confirmed";
    public const string BookingRescheduled = "booking.rescheduled";
    public const string BookingCancelled = "booking.cancelled";
    public const string BookingReminder = "booking.reminder";
    public const string VisitOnTheWay = "visit.on_the_way";
    public const string VisitArrived = "visit.arrived";
    public const string VisitStarted = "visit.started";
    public const string VisitCompleted = "visit.completed";
    public const string VisitCustomerUnavailable = "visit.customer_unavailable";
    public const string PaymentReceived = "payment.received";
    public const string JobAssigned = "job.assigned";
    public const string JobRemoved = "job.removed";
    public const string JobRescheduled = "job.rescheduled";

    private static readonly string[] Booking = ["reference", "date", "time", "plate"];
    private static readonly string[] Visit = ["reference", "employee", "plate"];

    public static readonly IReadOnlyList<NotificationEventDefinition> All =
    [
        new(BookingConfirmed, NotificationAudience.Customer, Booking,
            new("Booking confirmed", "تم تأكيد الحجز"),
            new("Your car wash {reference} is booked for {date} at {time}.", "تم حجز غسيل سيارتك {reference} يوم {date} الساعة {time}."),
            WhatsApp: true),
        new(BookingRescheduled, NotificationAudience.Customer, Booking,
            new("Booking rescheduled", "تم تغيير موعد الحجز"),
            new("Booking {reference} is now on {date} at {time}.", "أصبح موعد الحجز {reference} يوم {date} الساعة {time}."),
            WhatsApp: true),
        new(BookingCancelled, NotificationAudience.Customer, Booking,
            new("Booking cancelled", "تم إلغاء الحجز"),
            new("Booking {reference} on {date} at {time} was cancelled.", "تم إلغاء الحجز {reference} المقرر يوم {date} الساعة {time}."),
            WhatsApp: true),
        new(BookingReminder, NotificationAudience.Customer, Booking,
            new("Upcoming car wash", "تذكير بموعد الغسيل"),
            new("Reminder: your car wash {reference} is on {date} at {time}.", "تذكير: موعد غسيل سيارتك {reference} يوم {date} الساعة {time}."),
            WhatsApp: true),
        new(VisitOnTheWay, NotificationAudience.Customer, Visit,
            new("We're on the way", "نحن في الطريق إليك"),
            new("{employee} is on the way for booking {reference}.", "{employee} في الطريق إليك لتنفيذ الحجز {reference}."),
            WhatsApp: true),
        new(VisitArrived, NotificationAudience.Customer, Visit,
            new("We've arrived", "وصلنا"),
            new("{employee} has arrived for booking {reference}.", "وصل {employee} لتنفيذ الحجز {reference}."),
            WhatsApp: false),
        new(VisitStarted, NotificationAudience.Customer, Visit,
            new("Service started", "بدأت الخدمة"),
            new("Work on your car {plate} has started.", "بدأ العمل على سيارتك {plate}."),
            WhatsApp: false),
        new(VisitCompleted, NotificationAudience.Customer, Visit,
            new("Service completed", "اكتملت الخدمة"),
            new("Your car {plate} is ready. Please rate your experience.", "سيارتك {plate} جاهزة. يسعدنا تقييمك للخدمة."),
            WhatsApp: false),
        new(VisitCustomerUnavailable, NotificationAudience.Customer, Visit,
            new("We couldn't reach you", "لم نتمكن من الوصول إليك"),
            new("We couldn't reach you for booking {reference}. Contact us to book again.", "لم نتمكن من الوصول إليك لتنفيذ الحجز {reference}. تواصل معنا لإعادة الحجز."),
            WhatsApp: true),
        new(PaymentReceived, NotificationAudience.Customer, ["reference", "amount", "currency", "receipt"],
            new("Payment received", "تم استلام الدفعة"),
            new("We received {amount} {currency} for booking {reference}. Receipt {receipt}.", "استلمنا {amount} {currency} للحجز {reference}. رقم الإيصال {receipt}."),
            WhatsApp: true),
        new(JobAssigned, NotificationAudience.Employee, Booking,
            new("New job", "مهمة جديدة"),
            new("Booking {reference} on {date} at {time} ({plate}).", "الحجز {reference} يوم {date} الساعة {time} ({plate})."),
            WhatsApp: false),
        new(JobRemoved, NotificationAudience.Employee, Booking,
            new("Job removed", "تم سحب مهمة"),
            new("Booking {reference} on {date} at {time} is no longer assigned to you.", "لم يعد الحجز {reference} يوم {date} الساعة {time} من مهامك."),
            WhatsApp: false),
        new(JobRescheduled, NotificationAudience.Employee, Booking,
            new("Job moved", "تغيّر موعد مهمة"),
            new("Booking {reference} is now on {date} at {time}.", "أصبح موعد الحجز {reference} يوم {date} الساعة {time}."),
            WhatsApp: false),
    ];

    public static NotificationEventDefinition? Find(string key) => All.FirstOrDefault(e => e.Key == key);
}

/// <summary>
/// Admin edits to an event's template. Without a row the built-in default applies.
/// </summary>
public sealed partial class NotificationTemplate
{
    public const int MaxTitleLength = 100;
    public const int MaxBodyLength = 500;

    private NotificationTemplate() { }

    public string Event { get; private set; } = null!;

    public LocalizedText Title { get; private set; } = null!;

    public LocalizedText Body { get; private set; } = null!;

    public bool InApp { get; private set; }

    public bool Push { get; private set; }

    public bool WhatsApp { get; private set; }

    public bool Sms { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static NotificationTemplate Default(NotificationEventDefinition definition) => new()
    {
        Event = definition.Key,
        Title = definition.Title,
        Body = definition.Body,
        InApp = true,
        Push = true,
        WhatsApp = definition.WhatsApp,
        Sms = false,
    };

    public static NotificationTemplate Create(string eventKey, DateTimeOffset now) => new() { Event = eventKey, UpdatedAt = now };

    public void Update(LocalizedText title, LocalizedText body, bool inApp, bool push, bool whatsApp, bool sms, DateTimeOffset now)
    {
        Title = title;
        Body = body;
        InApp = inApp;
        Push = push;
        WhatsApp = whatsApp;
        Sms = sms;
        UpdatedAt = now;
    }

    /// <summary>Replaces <c>{name}</c> placeholders; unknown ones are left as they are.</summary>
    public static string Render(string text, IReadOnlyDictionary<string, string> values) =>
        PlaceholderPattern().Replace(text, m => values.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

    public static LocalizedText Render(LocalizedText text, IReadOnlyDictionary<string, LocalizedText> values) => new(
        Render(text.En, values.ToDictionary(v => v.Key, v => v.Value.En)),
        Render(text.Ar, values.ToDictionary(v => v.Key, v => v.Value.Ar)));

    public static IEnumerable<string> PlaceholdersIn(string text) =>
        PlaceholderPattern().Matches(text).Select(m => m.Groups[1].Value);

    [GeneratedRegex(@"\{([a-z_]+)\}")]
    private static partial Regex PlaceholderPattern();
}

/// <summary>Reminder timing (single row, admin-configurable). 0 turns a reminder off.</summary>
public sealed class NotificationSettings
{
    public const int SingletonId = 1;
    public const int MaxReminderMinutes = 7 * 24 * 60;

    private NotificationSettings() { }

    public int Id { get; private set; }

    public int FirstReminderMinutes { get; private set; }

    public int SecondReminderMinutes { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static NotificationSettings CreateDefault(DateTimeOffset now) =>
        new() { Id = SingletonId, FirstReminderMinutes = 24 * 60, SecondReminderMinutes = 120, UpdatedAt = now };

    public static bool IsValid(int first, int second) =>
        first is >= 0 and <= MaxReminderMinutes && second is >= 0 and <= MaxReminderMinutes;

    public void Update(int first, int second, DateTimeOffset now)
    {
        FirstReminderMinutes = first;
        SecondReminderMinutes = second;
        UpdatedAt = now;
    }

    public IReadOnlyList<int> Offsets =>
        new[] { FirstReminderMinutes, SecondReminderMinutes }.Where(m => m > 0).Distinct().OrderDescending().ToList();
}

/// <summary>The Contact Us page (single row). Complaints and questions go through these channels.</summary>
public sealed class ContactInfo
{
    public const int SingletonId = 1;

    private ContactInfo() { }

    public int Id { get; private set; }

    /// <summary>WhatsApp number in international format, e.g. +962791234567.</summary>
    public string? WhatsApp { get; private set; }

    public string? Phone { get; private set; }

    public string? Email { get; private set; }

    public string? Website { get; private set; }

    public LocalizedText? Address { get; private set; }

    public LocalizedText? WorkingHours { get; private set; }

    /// <summary>Short text shown above the contact options.</summary>
    public LocalizedText? Message { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static ContactInfo CreateEmpty(DateTimeOffset now) => new() { Id = SingletonId, UpdatedAt = now };

    public void Update(
        string? whatsApp, string? phone, string? email, string? website,
        LocalizedText? address, LocalizedText? workingHours, LocalizedText? message, DateTimeOffset now)
    {
        WhatsApp = whatsApp;
        Phone = phone;
        Email = email;
        Website = website;
        Address = address;
        WorkingHours = workingHours;
        Message = message;
        UpdatedAt = now;
    }
}
