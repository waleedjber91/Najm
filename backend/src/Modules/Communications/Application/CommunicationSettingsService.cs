using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Communications.Domain;

namespace Najm.Modules.Communications.Application;

public sealed record ContactInput(
    string? WhatsApp, string? Phone, string? Email, string? Website,
    LocalizedText? Address, LocalizedText? WorkingHours, LocalizedText? Message);

/// <summary>Reminder timing and the Contact Us page.</summary>
public sealed class CommunicationSettingsService(NajmDbContext db, TimeProvider clock)
{
    public async Task<NotificationSettings> GetSettingsAsync(CancellationToken ct) =>
        await db.Set<NotificationSettings>().SingleOrDefaultAsync(s => s.Id == NotificationSettings.SingletonId, ct)
        ?? NotificationSettings.CreateDefault(clock.GetUtcNow());

    public async Task<Result<NotificationSettings>> UpdateSettingsAsync(int firstReminderMinutes, int secondReminderMinutes, CancellationToken ct)
    {
        if (!NotificationSettings.IsValid(firstReminderMinutes, secondReminderMinutes))
        {
            return CommunicationErrors.SettingsInvalid;
        }

        var settings = await GetSettingsAsync(ct);
        if (db.Entry(settings).State == EntityState.Detached)
        {
            db.Add(settings);
        }

        settings.Update(firstReminderMinutes, secondReminderMinutes, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return settings;
    }

    public async Task<ContactInfo> GetContactAsync(CancellationToken ct) =>
        await db.Set<ContactInfo>().SingleOrDefaultAsync(c => c.Id == ContactInfo.SingletonId, ct)
        ?? ContactInfo.CreateEmpty(clock.GetUtcNow());

    public async Task<Result<ContactInfo>> UpdateContactAsync(ContactInput input, CancellationToken ct)
    {
        var whatsApp = Phone(input.WhatsApp);
        var phone = Phone(input.Phone);
        var email = TextNormalization.TrimToNull(input.Email);
        var website = TextNormalization.TrimToNull(input.Website);
        if (whatsApp is { Valid: false } || phone is { Valid: false }
            || (email is not null && (email.Length > 200 || !MailAddress.TryCreate(email, out _)))
            || (website is not null && (website.Length > 300 || !Uri.TryCreate(website, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
            || !TextOk(input.Address, 300) || !TextOk(input.WorkingHours, 300) || !TextOk(input.Message, 500))
        {
            return CommunicationErrors.ContactInvalid;
        }

        var contact = await GetContactAsync(ct);
        if (db.Entry(contact).State == EntityState.Detached)
        {
            db.Add(contact);
        }

        contact.Update(whatsApp?.Value, phone?.Value, email, website, Text(input.Address), Text(input.WorkingHours), Text(input.Message), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return contact;
    }

    /// <summary>International format: "+" then 8–15 digits (spaces and dashes are removed).</summary>
    private static (bool Valid, string Value)? Phone(string? value)
    {
        var cleaned = TextNormalization.TrimToNull(value)?.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        if (cleaned is null)
        {
            return null;
        }

        var valid = cleaned.Length is >= 9 and <= 16 && cleaned[0] == '+' && cleaned[1..].All(char.IsAsciiDigit);
        return (valid, cleaned);
    }

    private static LocalizedText? Text(LocalizedText? text)
    {
        var en = TextNormalization.TrimToNull(text?.En);
        var ar = TextNormalization.TrimToNull(text?.Ar);
        return en is null && ar is null ? null : new LocalizedText(en ?? ar!, ar ?? en!);
    }

    private static bool TextOk(LocalizedText? text, int max) =>
        text is null || ((text.En?.Trim().Length ?? 0) <= max && (text.Ar?.Trim().Length ?? 0) <= max);
}
