using System.Globalization;

namespace Najm.BuildingBlocks.Domain;

/// <summary>Text available in both supported languages (English and Arabic).</summary>
public sealed record LocalizedText(string En, string Ar)
{
    public string Get(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "ar" ? Ar : En;
}
