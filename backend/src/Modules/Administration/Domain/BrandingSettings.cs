using System.Text.RegularExpressions;

namespace Najm.Modules.Administration.Domain;

/// <summary>
/// The product's name, colour and logo, shown by the admin site and both apps. One row; the defaults apply
/// until an admin saves it.
/// </summary>
public sealed partial class BrandingSettings
{
    public const int SingletonId = 1;
    public const int MaxName = 40;
    public const int MaxLogoUrl = 500;

    public static readonly string[] Languages = ["ar", "en"];

    private BrandingSettings()
    {
    }

    public int Id { get; private set; } = SingletonId;

    public string AppNameEn { get; private set; } = "Najm";

    public string AppNameAr { get; private set; } = "نجم";

    /// <summary><c>#RRGGBB</c>.</summary>
    public string PrimaryColor { get; private set; } = "#0B5FFF";

    /// <summary>An https image URL, or null for the text logo.</summary>
    public string? LogoUrl { get; private set; }

    /// <summary>Language for new users and signed-out screens: <c>ar</c> or <c>en</c>.</summary>
    public string DefaultLanguage { get; private set; } = "ar";

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public uint Version { get; private set; }

    public static BrandingSettings Defaults() => new();

    /// <summary>Checks the values; null when valid, otherwise the first invalid field.</summary>
    public static string? Problem(BrandingValues values)
    {
        if (values.AppNameEn is not { Length: > 0 and <= MaxName })
        {
            return "appNameEn";
        }

        if (values.AppNameAr is not { Length: > 0 and <= MaxName })
        {
            return "appNameAr";
        }

        if (values.PrimaryColor is null || !ColorPattern().IsMatch(values.PrimaryColor))
        {
            return "primaryColor";
        }

        if (values.LogoUrl is not null &&
            (values.LogoUrl.Length > MaxLogoUrl || !Uri.TryCreate(values.LogoUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
        {
            return "logoUrl";
        }

        return Languages.Contains(values.DefaultLanguage) ? null : "defaultLanguage";
    }

    public void Update(BrandingValues values, Guid actor, DateTimeOffset now)
    {
        AppNameEn = values.AppNameEn!;
        AppNameAr = values.AppNameAr!;
        PrimaryColor = values.PrimaryColor!.ToUpperInvariant();
        LogoUrl = values.LogoUrl;
        DefaultLanguage = values.DefaultLanguage!;
        UpdatedAt = now;
        UpdatedBy = actor;
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();
}

public sealed record BrandingValues(string? AppNameEn, string? AppNameAr, string? PrimaryColor, string? LogoUrl, string? DefaultLanguage);
