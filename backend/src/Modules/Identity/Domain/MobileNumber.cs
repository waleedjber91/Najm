using System.Text;

namespace Najm.Modules.Identity.Domain;

/// <summary>
/// Normalizes Jordanian mobile numbers to E.164 (<c>+9627XXXXXXXX</c>).
/// Accepts local (07X…), international (+962 / 00962 / 962) forms, Arabic-Indic digits,
/// and common separators. Valid mobile prefixes are 77, 78 and 79.
/// </summary>
public static class MobileNumber
{
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var digits = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch is >= '0' and <= '9')
            {
                digits.Append(ch);
            }
            else if (ch is >= '٠' and <= '٩') // Arabic-Indic digits
            {
                digits.Append((char)('0' + (ch - '٠')));
            }
            else if (ch is >= '۰' and <= '۹') // Extended Arabic-Indic (Persian) digits
            {
                digits.Append((char)('0' + (ch - '۰')));
            }
            else if (ch == '+' && digits.Length == 0)
            {
                // Leading plus sign of an international number.
            }
            else if (char.IsWhiteSpace(ch) || ch is '-' or '(' or ')' or '.'
                     || ch is '‎' or '‏' || ch is >= '‪' and <= '‮')
            {
                // Separators and bidi control marks inserted by RTL keyboards.
            }
            else
            {
                return false;
            }
        }

        var national = digits.ToString();
        if (national.StartsWith("00962", StringComparison.Ordinal))
        {
            national = national[5..];
        }
        else if (national.StartsWith("962", StringComparison.Ordinal))
        {
            national = national[3..];
        }

        if (national.StartsWith('0'))
        {
            national = national[1..];
        }

        if (national.Length != 9 || national[0] != '7' || national[1] is not ('7' or '8' or '9'))
        {
            return false;
        }

        normalized = "+962" + national;
        return true;
    }
}
