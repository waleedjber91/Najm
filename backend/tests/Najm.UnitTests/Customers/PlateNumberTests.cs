using Najm.Modules.Customers.Domain;

namespace Najm.UnitTests.Customers;

public class PlateNumberTests
{
    [Theory]
    [InlineData("12-34567", "12-34567")]
    [InlineData("12 34567", "12-34567")]
    [InlineData(" 12 -  34567 ", "12-34567")]
    [InlineData("12/34567", "12-34567")]
    [InlineData("١٢-٣٤٥٦٧", "12-34567")]
    [InlineData("1234567", "1234567")]
    [InlineData("ab 123", "AB-123")]
    [InlineData("ب 123", "ب-123")]
    public void Normalizes_flexible_entry(string input, string expected)
    {
        Assert.True(PlateNumber.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void Different_separator_positions_stay_distinct()
    {
        PlateNumber.TryNormalize("12-34567", out var a);
        PlateNumber.TryNormalize("1-234567", out var b);

        Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("A")]
    [InlineData("ABC")] // no digits
    [InlineData("12#345")]
    [InlineData("123456789012345678901")] // too long
    public void Rejects_invalid_plates(string? input)
    {
        Assert.False(PlateNumber.TryNormalize(input, out _));
    }
}
