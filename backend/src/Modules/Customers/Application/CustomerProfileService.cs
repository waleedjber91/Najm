using System.Globalization;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Customers.Domain;

namespace Najm.Modules.Customers.Application;

public static class CustomerErrors
{
    public const int MaxNameLength = 100;

    public static readonly Error NameInvalid = new(
        "customers.name_invalid",
        ErrorType.Validation,
        new($"Name must be 1–{MaxNameLength} characters.", $"يجب أن يتكون الاسم من 1 إلى {MaxNameLength} حرفاً."));

    public static readonly Error EmailInvalid = new(
        "customers.email_invalid",
        ErrorType.Validation,
        new("Enter a valid email address.", "أدخل بريداً إلكترونياً صحيحاً."));

    public static readonly Error LanguageUnsupported = new(
        "customers.language_unsupported",
        ErrorType.Validation,
        new("Language must be 'ar' or 'en'.", "يجب أن تكون اللغة 'ar' أو 'en'."));

    public static readonly Error CustomerNotFound = new(
        "customers.not_found",
        ErrorType.NotFound,
        new("The customer was not found.", "العميل غير موجود."));
}

/// <summary>Partial update: <c>null</c> leaves a field unchanged; an empty string clears name/email.</summary>
public sealed record UpdateProfileCommand(string? FullName, string? Email, string? PreferredLanguage);

public sealed class CustomerProfileService(NajmDbContext db, TimeProvider clock)
{
    /// <summary>Returns the profile, creating it on first access (customers self-register via OTP).</summary>
    public async Task<CustomerProfile> GetOrCreateAsync(Guid userId, CancellationToken ct)
    {
        var profile = await db.Set<CustomerProfile>().SingleOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is not null)
        {
            return profile;
        }

        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        profile = CustomerProfile.Create(userId, language, clock.GetUtcNow());
        db.Add(profile);
        try
        {
            await db.SaveChangesAsync(ct);
            return profile;
        }
        catch (DbUpdateException)
        {
            // A concurrent request created it first.
            db.Entry(profile).State = EntityState.Detached;
            return await db.Set<CustomerProfile>().SingleAsync(p => p.UserId == userId, ct);
        }
    }

    public async Task<Result<CustomerProfile>> UpdateAsync(Guid userId, UpdateProfileCommand command, CancellationToken ct)
    {
        var profile = await GetOrCreateAsync(userId, ct);

        var fullName = profile.FullName;
        if (command.FullName is not null)
        {
            var trimmed = command.FullName.Trim();
            if (trimmed.Length > CustomerErrors.MaxNameLength)
            {
                return CustomerErrors.NameInvalid;
            }

            fullName = trimmed.Length == 0 ? null : trimmed;
        }

        var email = profile.Email;
        if (command.Email is not null)
        {
            var trimmed = command.Email.Trim();
            if (trimmed.Length == 0)
            {
                email = null;
            }
            else if (trimmed.Length > 254 || !MailAddress.TryCreate(trimmed, out var parsed) || parsed.Address != trimmed)
            {
                return CustomerErrors.EmailInvalid;
            }
            else
            {
                email = trimmed;
            }
        }

        var language = profile.PreferredLanguage;
        if (command.PreferredLanguage is not null)
        {
            language = command.PreferredLanguage.Trim().ToLowerInvariant();
            if (!CustomerProfile.SupportedLanguages.Contains(language))
            {
                return CustomerErrors.LanguageUnsupported;
            }
        }

        profile.Update(fullName, email, language, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return profile;
    }
}
