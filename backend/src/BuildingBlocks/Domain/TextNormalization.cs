using System.Text;

namespace Najm.BuildingBlocks.Domain;

public static class TextNormalization
{
    /// <summary>Converts Arabic-Indic and Extended Arabic-Indic digits to ASCII digits.</summary>
    public static string ToAsciiDigits(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            builder.Append(ch switch
            {
                >= '٠' and <= '٩' => (char)('0' + (ch - '٠')),
                >= '۰' and <= '۹' => (char)('0' + (ch - '۰')),
                _ => ch,
            });
        }

        return builder.ToString();
    }

    /// <summary>Trims and returns null for empty/whitespace input.</summary>
    public static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
