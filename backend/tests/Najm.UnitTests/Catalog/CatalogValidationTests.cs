using Najm.Modules.Catalog.Application;
using Najm.Modules.Catalog.Domain;

namespace Najm.UnitTests.Catalog;

public class CatalogValidationTests
{
    private static readonly Guid Sedan = Guid.NewGuid();
    private static readonly Guid Suv = Guid.NewGuid();

    [Fact]
    public void Lookup_names_are_trimmed_and_required()
    {
        var ok = CatalogValidation.Lookup("  Sedan ", " سيدان ", 1, true);
        Assert.True(ok.IsSuccess);
        Assert.Equal("Sedan", ok.Value.NameEn);
        Assert.Equal("سيدان", ok.Value.NameAr);

        Assert.Equal(CatalogErrors.NameInvalid, CatalogValidation.Lookup("Sedan", "  ", 0, true).Error);
        Assert.Equal(CatalogErrors.NameInvalid, CatalogValidation.Lookup(new string('a', 101), "x", 0, true).Error);
        Assert.Equal(CatalogErrors.SortOrderInvalid, CatalogValidation.Lookup("a", "b", -1, true).Error);
    }

    [Fact]
    public void Valid_prices_pass()
    {
        var result = CatalogValidation.Prices([new(Sedan, 7.5m, 45), new(Suv, 9.250m, 60)]);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(0, 45)]        // free
    [InlineData(-1, 45)]       // negative
    [InlineData(7.1234, 45)]   // more than 3 decimals (fils)
    [InlineData(10000, 45)]    // too expensive
    [InlineData(7.5, 4)]       // too short
    [InlineData(7.5, 481)]     // too long
    public void Invalid_price_or_duration_is_rejected(decimal price, int minutes)
    {
        Assert.Equal(CatalogErrors.PricesInvalid, CatalogValidation.Prices([new(Sedan, price, minutes)]).Error);
    }

    [Fact]
    public void Same_vehicle_category_cannot_be_priced_twice()
    {
        var result = CatalogValidation.Prices([new(Sedan, 5m, 30), new(Sedan, 6m, 30)]);

        Assert.Equal(CatalogErrors.PricesInvalid, result.Error);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("https://cdn.example.com/p.jpg", true)]
    [InlineData("http://cdn.example.com/p.jpg", false)]
    [InlineData("not a url", false)]
    public void Image_url_must_be_https(string? url, bool valid)
    {
        Assert.Equal(valid, CatalogValidation.ImageUrl(url).IsSuccess);
    }

    [Fact]
    public void Features_need_both_languages()
    {
        Assert.True(CatalogValidation.Features([new("Hand wash", "غسيل يدوي")]).IsSuccess);
        Assert.False(CatalogValidation.Features([new("Hand wash", " ")]).IsSuccess);
        Assert.False(CatalogValidation.Features(Enumerable.Repeat(new PackageFeature("a", "b"), 21).ToList()).IsSuccess);
    }

    [Fact]
    public void Updating_prices_keeps_existing_rows_and_drops_removed_ones()
    {
        var now = DateTimeOffset.UnixEpoch;
        var content = new OfferingContent("Wash", "غسيل", null, null, 0, true);
        var package = ServicePackage.Create(Guid.NewGuid(), content, null, [], [new(Sedan, 5m, 30), new(Suv, 7m, 40)], now);
        var sedanRow = package.PriceFor(Sedan);

        package.Update(package.CategoryId, content, null, [], [new(Sedan, 6m, 35)], now);

        Assert.Single(package.Prices);
        Assert.Same(sedanRow, package.PriceFor(Sedan));
        Assert.Equal(6m, sedanRow!.Price);
        Assert.Null(package.PriceFor(Suv));
    }
}
