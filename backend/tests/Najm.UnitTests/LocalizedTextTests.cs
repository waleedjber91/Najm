using System.Globalization;
using Najm.BuildingBlocks.Domain;

namespace Najm.UnitTests;

public class LocalizedTextTests
{
    private readonly LocalizedText _text = new("Hello", "مرحبا");

    [Theory]
    [InlineData("ar", "مرحبا")]
    [InlineData("ar-JO", "مرحبا")]
    [InlineData("en", "Hello")]
    [InlineData("fr", "Hello")] // unsupported languages fall back to English
    public void Picks_text_for_culture(string culture, string expected)
    {
        Assert.Equal(expected, _text.Get(CultureInfo.GetCultureInfo(culture)));
    }
}
