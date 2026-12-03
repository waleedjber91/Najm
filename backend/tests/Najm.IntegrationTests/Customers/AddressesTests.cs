using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Customers;

[Collection(ApiTestGroup.Name)]
public class AddressesTests(NajmApiFactory factory)
{
    private static object Address(string label, bool isDefault = false) => new
    {
        label,
        latitude = 31.95,
        longitude = 35.88,
        buildingNumber = "12",
        floor = "3",
        accessInstructions = "Ring the bell twice",
        isDefault,
    };

    private static async Task<JsonElement[]> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement[]>("/api/v1/me/addresses"))!;

    [Fact]
    public async Task First_address_becomes_default_and_default_can_be_switched()
    {
        using var client = await factory.CustomerClientAsync();

        var home = await client.CreateAsync("/api/v1/me/addresses", Address("Home"));
        var work = await client.CreateAsync("/api/v1/me/addresses", Address("Work"));
        Assert.True(home.GetProperty("isDefault").GetBoolean());
        Assert.False(work.GetProperty("isDefault").GetBoolean());

        var switched = await client.PostAsync(new Uri($"/api/v1/me/addresses/{work.Id()}/default", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);

        var list = await ListAsync(client);
        Assert.Equal(work.Id(), Assert.Single(list, a => a.GetProperty("isDefault").GetBoolean()).Id());
    }

    [Fact]
    public async Task Making_the_current_default_default_again_keeps_it()
    {
        using var client = await factory.CustomerClientAsync();
        var home = await client.CreateAsync("/api/v1/me/addresses", Address("Home"));

        await client.PostAsync(new Uri($"/api/v1/me/addresses/{home.Id()}/default", UriKind.Relative), null);

        Assert.True(Assert.Single(await ListAsync(client)).GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task New_address_can_take_over_default()
    {
        using var client = await factory.CustomerClientAsync();
        await client.CreateAsync("/api/v1/me/addresses", Address("Home"));

        var work = await client.CreateAsync("/api/v1/me/addresses", Address("Work", isDefault: true));

        var list = await ListAsync(client);
        Assert.Equal(work.Id(), Assert.Single(list, a => a.GetProperty("isDefault").GetBoolean()).Id());
    }

    [Fact]
    public async Task Removing_default_promotes_another_address()
    {
        using var client = await factory.CustomerClientAsync();
        var home = await client.CreateAsync("/api/v1/me/addresses", Address("Home"));
        var work = await client.CreateAsync("/api/v1/me/addresses", Address("Work"));

        var removed = await client.DeleteAsync(new Uri($"/api/v1/me/addresses/{home.Id()}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        var remaining = Assert.Single(await ListAsync(client));
        Assert.Equal(work.Id(), remaining.Id());
        Assert.True(remaining.GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task Update_replaces_fields()
    {
        using var client = await factory.CustomerClientAsync();
        var home = await client.CreateAsync("/api/v1/me/addresses", Address("Home"));

        var update = await client.PutAsJsonAsync($"/api/v1/me/addresses/{home.Id()}",
            new { label = "Parents", latitude = 31.99, longitude = 35.91, landmark = "Near the mosque" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var saved = await client.GetFromJsonAsync<JsonElement>($"/api/v1/me/addresses/{home.Id()}");
        Assert.Equal("Parents", saved.GetProperty("label").GetString());
        Assert.Equal("Near the mosque", saved.GetProperty("landmark").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("floor").ValueKind);
        Assert.True(saved.GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task Customers_cannot_see_each_others_addresses()
    {
        using var owner = await factory.CustomerClientAsync();
        using var other = await factory.CustomerClientAsync();
        var home = await owner.CreateAsync("/api/v1/me/addresses", Address("Home"));

        var get = await other.GetAsync(new Uri($"/api/v1/me/addresses/{home.Id()}", UriKind.Relative));
        var delete = await other.DeleteAsync(new Uri($"/api/v1/me/addresses/{home.Id()}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Single(await ListAsync(owner));
    }

    [Fact]
    public async Task Invalid_address_is_rejected()
    {
        using var client = await factory.CustomerClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/me/addresses", new { label = "Home", latitude = 0, longitude = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("customers.address_location_invalid", await response.ErrorCodeAsync());
    }
}
