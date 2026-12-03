using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Customers;

[Collection(ApiTestGroup.Name)]
public class VehiclesTests(NajmApiFactory factory)
{
    private static object Vehicle(VehicleRefs refs, string plate, int year = 2020, Guid? modelId = null, Guid? colorId = null) => new
    {
        vehicleCategoryId = refs.CategoryId,
        makeId = refs.MakeId,
        modelId = modelId ?? refs.ModelId,
        colorId = colorId ?? refs.ColorId,
        year,
        plateNumber = plate,
    };

    [Fact]
    public async Task Customer_adds_vehicle_with_localized_names_and_normalized_plate()
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        using var client = await factory.CustomerClientAsync();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");

        var vehicle = await client.CreateAsync("/api/v1/me/vehicles", Vehicle(refs, "١٢ ٣٤٥٦٧"));

        Assert.Equal("12-34567", vehicle.GetProperty("plateNumber").GetString());
        Assert.True(vehicle.GetProperty("isDefault").GetBoolean());
        Assert.EndsWith(" ع", vehicle.GetProperty("make").GetProperty("name").GetString(), StringComparison.Ordinal);
        Assert.Equal(refs.ModelId, vehicle.GetProperty("model").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Same_plate_cannot_be_saved_twice_but_can_after_removal()
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        using var client = await factory.CustomerClientAsync();
        var first = await client.CreateAsync("/api/v1/me/vehicles", Vehicle(refs, "12-34567"));

        var duplicate = await client.PostAsJsonAsync("/api/v1/me/vehicles", Vehicle(refs, "12 34567"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("customers.plate_duplicate", await duplicate.ErrorCodeAsync());

        await client.DeleteAsync(new Uri($"/api/v1/me/vehicles/{first.Id()}", UriKind.Relative));
        await client.CreateAsync("/api/v1/me/vehicles", Vehicle(refs, "12-34567"));
    }

    [Fact]
    public async Task Model_must_belong_to_selected_make()
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        var otherMake = await admin.CreateVehicleRefsAsync();
        using var client = await factory.CustomerClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/me/vehicles", Vehicle(refs, "55-12345", modelId: otherMake.ModelId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("catalog.vehicle_model_invalid", await response.ErrorCodeAsync());
    }

    [Fact]
    public async Task Deactivated_selection_is_blocked_for_new_vehicles_but_kept_on_existing_ones()
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        using var client = await factory.CustomerClientAsync();
        var vehicle = await client.CreateAsync("/api/v1/me/vehicles", Vehicle(refs, "10-11111"));

        await admin.PutAsJsonAsync($"/api/v1/admin/vehicle-colors/{refs.ColorId}",
            new { nameEn = TestData.Unique("Old"), nameAr = TestData.Unique("قديم"), isActive = false });

        var newVehicle = await client.PostAsJsonAsync("/api/v1/me/vehicles", Vehicle(refs, "10-22222"));
        Assert.Equal("catalog.vehicle_color_invalid", await newVehicle.ErrorCodeAsync());

        var edit = await client.PutAsJsonAsync($"/api/v1/me/vehicles/{vehicle.Id()}", Vehicle(refs, "10-11111", year: 2021));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
    }

    [Fact]
    public async Task Default_vehicle_switches_and_is_promoted_on_removal()
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        using var client = await factory.CustomerClientAsync();
        var first = await client.CreateAsync("/api/v1/me/vehicles", Vehicle(refs, "20-11111"));
        var second = await client.CreateAsync("/api/v1/me/vehicles", Vehicle(refs, "20-22222"));

        await client.PostAsync(new Uri($"/api/v1/me/vehicles/{second.Id()}/default", UriKind.Relative), null);
        var list = await client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/vehicles");
        Assert.Equal(second.Id(), Assert.Single(list!, v => v.GetProperty("isDefault").GetBoolean()).Id());

        await client.DeleteAsync(new Uri($"/api/v1/me/vehicles/{second.Id()}", UriKind.Relative));
        var remaining = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/vehicles"))!);
        Assert.Equal(first.Id(), remaining.Id());
        Assert.True(remaining.GetProperty("isDefault").GetBoolean());
    }

    [Theory]
    [InlineData("12-34567", 1949, "customers.vehicle_year_invalid")]
    [InlineData("ABC", 2020, "customers.plate_invalid")]
    public async Task Invalid_vehicle_is_rejected(string plate, int year, string expectedCode)
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        using var client = await factory.CustomerClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/me/vehicles", Vehicle(refs, plate, year));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedCode, await response.ErrorCodeAsync());
    }

    [Fact]
    public async Task Customers_cannot_touch_each_others_vehicles()
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        using var owner = await factory.CustomerClientAsync();
        using var other = await factory.CustomerClientAsync();
        var vehicle = await owner.CreateAsync("/api/v1/me/vehicles", Vehicle(refs, "30-11111"));

        var edit = await other.PutAsJsonAsync($"/api/v1/me/vehicles/{vehicle.Id()}", Vehicle(refs, "30-99999"));

        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
    }
}
