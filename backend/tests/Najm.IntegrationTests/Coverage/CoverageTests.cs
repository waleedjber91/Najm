using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Coverage;

[Collection(ApiTestGroup.Name)]
public class CoverageTests(NajmApiFactory factory)
{
    private static string CheckUrl(double lat, double lng) =>
        FormattableString.Invariant($"/api/v1/coverage/check?latitude={lat}&longitude={lng}");

    [Fact]
    public async Task Location_inside_active_area_is_covered()
    {
        using var admin = await factory.AdminClientAsync();
        var name = TestData.Unique("Abdoun");
        var (areaId, lat, lng) = await admin.CreateAreaAsync(name);

        using var guest = factory.CreateClient();
        guest.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");

        var inside = await guest.GetFromJsonAsync<JsonElement>(CheckUrl(lat, lng));
        Assert.True(inside.GetProperty("isCovered").GetBoolean());
        Assert.Equal(areaId, inside.GetProperty("serviceArea").GetProperty("id").GetGuid());
        Assert.Equal(name + " ع", inside.GetProperty("serviceArea").GetProperty("name").GetString());

        var outside = await guest.GetFromJsonAsync<JsonElement>(CheckUrl(lat + 0.01, lng));
        Assert.False(outside.GetProperty("isCovered").GetBoolean());
        Assert.Equal(JsonValueKind.Null, outside.GetProperty("serviceArea").ValueKind);
    }

    [Fact]
    public async Task Deactivated_area_no_longer_covers()
    {
        using var admin = await factory.AdminClientAsync();
        var (areaId, lat, lng) = await admin.CreateAreaAsync(TestData.Unique("Khalda"));

        var deactivate = await admin.PutAsJsonAsync($"/api/v1/admin/service-areas/{areaId}", new
        {
            nameEn = "Khalda",
            nameAr = "خلدا",
            isActive = false,
            boundary = TestData.Square(lat, lng),
        });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        using var guest = factory.CreateClient();
        var check = await guest.GetFromJsonAsync<JsonElement>(CheckUrl(lat, lng));
        Assert.False(check.GetProperty("isCovered").GetBoolean());
    }

    [Fact]
    public async Task Invalid_boundary_is_rejected()
    {
        using var admin = await factory.AdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/v1/admin/service-areas", new
        {
            nameEn = "Swapped",
            nameAr = "مقلوب",
            boundary = new[] { new { latitude = 35.85, longitude = 31.94 }, new { latitude = 35.9, longitude = 31.94 }, new { latitude = 35.9, longitude = 31.98 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("coverage.boundary_invalid", await response.ErrorCodeAsync());
    }

    [Fact]
    public async Task Coverage_check_requires_coordinates()
    {
        using var guest = factory.CreateClient();

        var response = await guest.GetAsync(new Uri("/api/v1/coverage/check?latitude=31.9", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
