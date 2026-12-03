using Najm.Modules.Customers.Application;

namespace Najm.UnitTests.Customers;

public class AddressValidationTests
{
    private static AddressInput Valid() => new(
        " Home ", 31.95, 35.88, "Zahran St", "12", "3", "5", "Near 3rd circle", "Ring twice", null, "  ");

    [Fact]
    public void Valid_address_is_trimmed_and_blank_fields_become_null()
    {
        var result = AddressService.Validate(Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal("Home", result.Value.Label);
        Assert.Null(result.Value.ParkingDetails);
    }

    [Fact]
    public void Label_is_required() =>
        Assert.Equal(CustomerAssetErrors.AddressLabelInvalid, AddressService.Validate(Valid() with { Label = " " }).Error);

    [Theory]
    [InlineData(91, 35.8)]
    [InlineData(31.9, 181)]
    [InlineData(0, 0)] // unset map pin
    [InlineData(double.NaN, 35.8)]
    public void Invalid_location_is_rejected(double lat, double lng) =>
        Assert.Equal(CustomerAssetErrors.AddressLocationInvalid,
            AddressService.Validate(Valid() with { Latitude = lat, Longitude = lng }).Error);

    [Fact]
    public void Overlong_details_are_rejected() =>
        Assert.Equal(CustomerAssetErrors.AddressDetailsInvalid,
            AddressService.Validate(Valid() with { AccessInstructions = new string('x', 501) }).Error);
}
