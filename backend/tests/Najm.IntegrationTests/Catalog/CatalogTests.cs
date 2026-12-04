using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests.Catalog;

[Collection(ApiTestGroup.Name)]
public class CatalogTests(NajmApiFactory factory)
{
    [Fact]
    public async Task Public_lookups_show_only_active_items_in_requested_language()
    {
        using var admin = await factory.AdminClientAsync();
        var active = TestData.Unique("SUV");
        var hidden = TestData.Unique("Hidden");
        await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", active);
        await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", hidden, isActive: false);

        using var guest = factory.CreateClient();
        guest.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
        var names = (await guest.GetFromJsonAsync<JsonElement[]>("/api/v1/catalog/vehicle-categories"))!
            .Select(c => c.GetProperty("name").GetString()).ToList();

        Assert.Contains(active + " ع", names);
        Assert.DoesNotContain(hidden + " ع", names);
    }

    [Fact]
    public async Task Lookup_names_must_be_unique_ignoring_case()
    {
        using var admin = await factory.AdminClientAsync();
        var name = TestData.Unique("Red");
        await admin.CreateLookupAsync("/api/v1/admin/vehicle-colors", name);

        var duplicate = await admin.PostAsJsonAsync("/api/v1/admin/vehicle-colors",
            new { nameEn = name.ToUpperInvariant(), nameAr = TestData.Unique("أحمر") });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("catalog.name_duplicate", await duplicate.ErrorCodeAsync());
    }

    [Fact]
    public async Task Models_are_listed_per_make_and_hidden_when_make_is_deactivated()
    {
        using var admin = await factory.AdminClientAsync();
        var refs = await admin.CreateVehicleRefsAsync();
        using var guest = factory.CreateClient();

        var models = await guest.GetFromJsonAsync<JsonElement[]>($"/api/v1/catalog/vehicle-makes/{refs.MakeId}/models");
        Assert.Contains(models!, m => m.Id() == refs.ModelId);

        var deactivate = await admin.PutAsJsonAsync($"/api/v1/admin/vehicle-makes/{refs.MakeId}",
            new { nameEn = TestData.Unique("Toyota"), nameAr = TestData.Unique("تويوتا"), isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        var after = await guest.GetFromJsonAsync<JsonElement[]>($"/api/v1/catalog/vehicle-makes/{refs.MakeId}/models");
        Assert.Empty(after!);
    }

    [Fact]
    public async Task Package_is_offered_only_for_priced_vehicle_categories()
    {
        using var admin = await factory.AdminClientAsync();
        var category = await admin.CreateLookupAsync("/api/v1/admin/catalog/categories", TestData.Unique("Exterior"));
        var sedan = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Sedan"));
        var pickup = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Pickup"));
        var package = (await admin.CreateAsync("/api/v1/admin/catalog/packages", new
        {
            categoryId = category,
            nameEn = "Express Wash",
            nameAr = "غسيل سريع",
            descriptionEn = "Exterior hand wash",
            descriptionAr = "غسيل خارجي يدوي",
            features = new[] { new { en = "Foam wash", ar = "غسيل بالرغوة" } },
            prices = new[] { new { vehicleCategoryId = sedan, price = 7.5m, durationMinutes = 45 } },
        })).Id();

        using var guest = factory.CreateClient();
        guest.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");

        var forSedan = await guest.GetFromJsonAsync<JsonElement[]>($"/api/v1/catalog/packages?vehicleCategoryId={sedan}");
        var listed = Assert.Single(forSedan!, p => p.Id() == package);
        Assert.Equal("غسيل سريع", listed.GetProperty("name").GetString());
        Assert.Equal("غسيل بالرغوة", listed.GetProperty("features")[0].GetString());
        var price = Assert.Single(listed.GetProperty("prices").EnumerateArray());
        Assert.Equal(7.5m, price.GetProperty("price").GetDecimal());
        Assert.Equal(45, price.GetProperty("durationMinutes").GetInt32());

        var forPickup = await guest.GetFromJsonAsync<JsonElement[]>($"/api/v1/catalog/packages?vehicleCategoryId={pickup}");
        Assert.DoesNotContain(forPickup!, p => p.Id() == package);
    }

    [Fact]
    public async Task Updating_a_package_replaces_its_prices()
    {
        using var admin = await factory.AdminClientAsync();
        var category = await admin.CreateLookupAsync("/api/v1/admin/catalog/categories", TestData.Unique("Interior"));
        var sedan = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Sedan"));
        var suv = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("SUV"));
        object Body(params object[] prices) => new { categoryId = category, nameEn = "Interior", nameAr = "داخلي", prices };
        var package = (await admin.CreateAsync("/api/v1/admin/catalog/packages",
            Body(new { vehicleCategoryId = sedan, price = 10m, durationMinutes = 60 }))).Id();

        var update = await admin.PutAsJsonAsync($"/api/v1/admin/catalog/packages/{package}",
            Body(new { vehicleCategoryId = suv, price = 12.250m, durationMinutes = 75 }));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var saved = await admin.GetFromJsonAsync<JsonElement>($"/api/v1/admin/catalog/packages/{package}");
        var price = Assert.Single(saved.GetProperty("prices").EnumerateArray());
        Assert.Equal(suv, price.GetProperty("vehicleCategoryId").GetGuid());
        Assert.Equal(12.250m, price.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task Package_prices_must_reference_existing_vehicle_categories()
    {
        using var admin = await factory.AdminClientAsync();
        var category = await admin.CreateLookupAsync("/api/v1/admin/catalog/categories", TestData.Unique("Steam"));

        var response = await admin.PostAsJsonAsync("/api/v1/admin/catalog/packages", new
        {
            categoryId = category,
            nameEn = "Steam",
            nameAr = "بخار",
            prices = new[] { new { vehicleCategoryId = Guid.NewGuid(), price = 5m, durationMinutes = 30 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("catalog.price_vehicle_category_invalid", await response.ErrorCodeAsync());
    }

    [Fact]
    public async Task Inactive_package_is_not_public()
    {
        using var admin = await factory.AdminClientAsync();
        var category = await admin.CreateLookupAsync("/api/v1/admin/catalog/categories", TestData.Unique("Polish"));
        var sedan = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Sedan"));
        var package = (await admin.CreateAsync("/api/v1/admin/catalog/packages", new
        {
            categoryId = category,
            nameEn = "Polish",
            nameAr = "تلميع",
            isActive = false,
            prices = new[] { new { vehicleCategoryId = sedan, price = 25m, durationMinutes = 120 } },
        })).Id();

        using var guest = factory.CreateClient();
        var response = await guest.GetAsync(new Uri($"/api/v1/catalog/packages/{package}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Extras_are_filtered_by_vehicle_category()
    {
        using var admin = await factory.AdminClientAsync();
        var sedan = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Sedan"));
        var van = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", TestData.Unique("Van"));
        var extra = (await admin.CreateAsync("/api/v1/admin/catalog/extras", new
        {
            nameEn = "Engine bay cleaning",
            nameAr = "تنظيف المحرك",
            prices = new[] { new { vehicleCategoryId = sedan, price = 3m, durationMinutes = 15 } },
        })).Id();

        using var guest = factory.CreateClient();
        Assert.Contains(await guest.GetFromJsonAsync<JsonElement[]>($"/api/v1/catalog/extras?vehicleCategoryId={sedan}") ?? [], e => e.Id() == extra);
        Assert.DoesNotContain(await guest.GetFromJsonAsync<JsonElement[]>($"/api/v1/catalog/extras?vehicleCategoryId={van}") ?? [], e => e.Id() == extra);
    }

    [Fact]
    public async Task Admin_endpoints_reject_customers_and_guests()
    {
        using var customer = await factory.CustomerClientAsync();
        using var guest = factory.CreateClient();
        var body = new { nameEn = TestData.Unique("X"), nameAr = TestData.Unique("س") };

        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync("/api/v1/admin/vehicle-makes", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync("/api/v1/admin/vehicle-makes", body)).StatusCode);
    }
}
