using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Catalog;

[Collection(ApiTestGroup.Name)]
public class VehicleMakeLogoTests(NajmApiFactory factory)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid makeId, byte[] bytes)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "logo.png");
        return client.PutAsync($"/api/v1/admin/vehicle-makes/{makeId}/logo", form);
    }

    private async Task<string?> PublicLogoAsync(Guid makeId)
    {
        using var guest = factory.CreateClient();
        var makes = (await guest.GetFromJsonAsync<JsonElement[]>("/api/v1/catalog/vehicle-makes"))!;
        var logo = makes.Single(m => m.Id() == makeId).GetProperty("logoUrl");
        return logo.ValueKind == JsonValueKind.Null ? null : logo.GetString();
    }

    [Fact]
    public async Task Admin_uploads_a_logo_that_guests_can_load_and_cache()
    {
        using var admin = await factory.AdminClientAsync();
        var make = await admin.CreateLookupAsync("/api/v1/admin/vehicle-makes", TestData.Unique("Kia"));
        Assert.Null(await PublicLogoAsync(make));

        var upload = await UploadAsync(admin, make, Png);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var url = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("logoUrl").GetString()!;
        Assert.Equal(url, await PublicLogoAsync(make));

        using var guest = factory.CreateClient();
        var image = await guest.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.Contains("immutable", image.Headers.CacheControl?.ToString());
        Assert.Equal(Png, await image.Content.ReadAsByteArrayAsync());

        // A new picture gets a new address; the old file is gone.
        var replaced = (await (await UploadAsync(admin, make, Png)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("logoUrl").GetString();
        Assert.NotEqual(url, replaced);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(url)).StatusCode);

        var removed = await admin.DeleteAsync($"/api/v1/admin/vehicle-makes/{make}/logo");
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Null(await PublicLogoAsync(make));
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync(replaced)).StatusCode);
    }

    [Fact]
    public async Task Only_small_png_jpeg_or_webp_pictures_are_accepted_and_only_from_admins()
    {
        using var admin = await factory.AdminClientAsync();
        var make = await admin.CreateLookupAsync("/api/v1/admin/vehicle-makes", TestData.Unique("Mazda"));

        var text = await UploadAsync(admin, make, "<svg onload=alert(1)>"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        Assert.Equal("catalog.logo_invalid", await text.ErrorCodeAsync());

        var big = new byte[600 * 1024];
        Png.CopyTo(big, 0);
        var tooLarge = await UploadAsync(admin, make, big);
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Equal("catalog.logo_too_large", await tooLarge.ErrorCodeAsync());

        using var guest = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(guest, make, Png)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(admin, Guid.NewGuid(), Png)).StatusCode);
    }
}
