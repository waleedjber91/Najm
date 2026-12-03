using Najm.Modules.Identity.Domain;

namespace Najm.UnitTests.Identity;

public class MobileNumberTests
{
    [Theory]
    [InlineData("0791234567")]
    [InlineData("791234567")]
    [InlineData("+962791234567")]
    [InlineData("00962791234567")]
    [InlineData("962791234567")]
    [InlineData("+962 079 123 4567")]
    [InlineData("079-123-4567")]
    [InlineData(" (079) 123 4567 ")]
    [InlineData("٠٧٩١٢٣٤٥٦٧")] // Arabic-Indic digits
    [InlineData("۰۷۹۱۲۳۴۵۶۷")] // Extended Arabic-Indic digits
    [InlineData("‎0791234567")] // LTR mark from RTL keyboards
    public void Normalizes_valid_jordanian_mobile_to_e164(string input)
    {
        Assert.True(MobileNumber.TryNormalize(input, out var normalized));
        Assert.Equal("+962791234567", normalized);
    }

    [Theory]
    [InlineData("0771234567", "+962771234567")]
    [InlineData("0781234567", "+962781234567")]
    public void Accepts_all_mobile_operator_prefixes(string input, string expected)
    {
        Assert.True(MobileNumber.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("065123456")] // landline
    [InlineData("0761234567")] // invalid prefix
    [InlineData("079123456")] // too short
    [InlineData("07912345678")] // too long
    [InlineData("+966791234567")] // other country
    [InlineData("079abc4567")]
    [InlineData("079+1234567")]
    public void Rejects_invalid_numbers(string? input)
    {
        Assert.False(MobileNumber.TryNormalize(input, out _));
    }
}
