using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Customers;

[Collection(ApiTestGroup.Name)]
public class MeEndpointTests(NajmApiFactory factory)
{
    private async Task<HttpClient> SignedInCustomerAsync()
    {
        var client = factory.CreateClient();
        var auth = await client.SignInAsync(NajmApiFactory.NewMobile());
        return client.WithBearer(auth.GetProperty("accessToken").GetString()!);
    }

    [Fact]
    public async Task Customer_updates_profile_partially()
    {
        using var client = await SignedInCustomerAsync();

        var update = await client.PatchAsJsonAsync("/api/v1/me", new { fullName = "  Lina Haddad ", preferredLanguage = "AR" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var email = await client.PatchAsJsonAsync("/api/v1/me", new { email = "lina@example.com" });
        Assert.Equal(HttpStatusCode.OK, email.StatusCode);

        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/me");
        Assert.Equal("Lina Haddad", me.GetProperty("fullName").GetString());
        Assert.Equal("ar", me.GetProperty("preferredLanguage").GetString());
        Assert.Equal("lina@example.com", me.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Empty_string_clears_optional_fields()
    {
        using var client = await SignedInCustomerAsync();
        await client.PatchAsJsonAsync("/api/v1/me", new { email = "x@example.com" });

        var cleared = await client.PatchAsJsonAsync("/api/v1/me", new { email = "" });
        var body = await cleared.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(JsonValueKind.Null, body.GetProperty("email").ValueKind);
    }

    [Theory]
    [InlineData("email", "not-an-email", "customers.email_invalid")]
    [InlineData("preferredLanguage", "fr", "customers.language_unsupported")]
    public async Task Invalid_values_are_rejected(string field, string value, string expectedCode)
    {
        using var client = await SignedInCustomerAsync();

        var response = await client.PatchAsJsonAsync("/api/v1/me", new Dictionary<string, string> { [field] = value });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedCode, await response.ErrorCodeAsync());
    }

    [Fact]
    public async Task Overlong_name_is_rejected()
    {
        using var client = await SignedInCustomerAsync();

        var response = await client.PatchAsJsonAsync("/api/v1/me", new { fullName = new string('a', 101) });

        Assert.Equal("customers.name_invalid", await response.ErrorCodeAsync());
    }
}
