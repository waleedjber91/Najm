using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Najm.IntegrationTests.Infrastructure;

public sealed record VehicleRefs(Guid CategoryId, Guid MakeId, Guid ModelId, Guid ColorId);

/// <summary>Helpers to create catalog/coverage data through the admin API. Names are unique per call
/// because all tests share one database.</summary>
public static class TestData
{
    private static int _areaCounter;

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..10]}";

    public static async Task<HttpClient> AdminClientAsync(this NajmApiFactory factory)
    {
        var client = factory.CreateClient();
        var auth = await client.SignInAsync(NajmApiFactory.BootstrapAdminMobile, "Admin");
        return client.WithBearer(auth.GetProperty("accessToken").GetString()!);
    }

    public static async Task<HttpClient> CustomerClientAsync(this NajmApiFactory factory)
    {
        var client = factory.CreateClient();
        var auth = await client.SignInAsync(NajmApiFactory.NewMobile());
        return client.WithBearer(auth.GetProperty("accessToken").GetString()!);
    }

    /// <summary>POSTs and asserts 201; returns the response body.</summary>
    public static async Task<JsonElement> CreateAsync(this HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"POST {url} → {(int)response.StatusCode}: {json}");
        return json;
    }

    public static Guid Id(this JsonElement json) => json.GetProperty("id").GetGuid();

    public static async Task<Guid> CreateLookupAsync(this HttpClient admin, string url, string name, bool isActive = true) =>
        (await admin.CreateAsync(url, new { nameEn = name, nameAr = name + " ع", isActive })).Id();

    public static async Task<VehicleRefs> CreateVehicleRefsAsync(this HttpClient admin)
    {
        var category = await admin.CreateLookupAsync("/api/v1/admin/vehicle-categories", Unique("Sedan"));
        var make = await admin.CreateLookupAsync("/api/v1/admin/vehicle-makes", Unique("Toyota"));
        var model = (await admin.CreateAsync("/api/v1/admin/vehicle-models",
            new { makeId = make, nameEn = Unique("Corolla"), nameAr = Unique("كورولا") })).Id();
        var color = await admin.CreateLookupAsync("/api/v1/admin/vehicle-colors", Unique("White"));
        return new VehicleRefs(category, make, model, color);
    }

    /// <summary>A small square service area at a location no other test uses. Returns (areaId, center).</summary>
    public static async Task<(Guid AreaId, double Lat, double Lng)> CreateAreaAsync(this HttpClient admin, string name, bool isActive = true)
    {
        var (lat, lng) = NextAreaCenter();
        var area = await admin.CreateAsync("/api/v1/admin/service-areas", new
        {
            nameEn = name,
            nameAr = name + " ع",
            isActive,
            boundary = Square(lat, lng),
        });
        return (area.Id(), lat, lng);
    }

    public static object[] Square(double lat, double lng, double half = 0.002) =>
    [
        new { latitude = lat - half, longitude = lng - half },
        new { latitude = lat - half, longitude = lng + half },
        new { latitude = lat + half, longitude = lng + half },
        new { latitude = lat + half, longitude = lng - half },
    ];

    private static (double Lat, double Lng) NextAreaCenter()
    {
        var n = Interlocked.Increment(ref _areaCounter) + Random.Shared.Next(0, 100) * 40;
        // Areas are 0.004° wide on a 0.02° grid, so a point 0.01° away is always uncovered.
        return (30.0 + (n % 150) * 0.02, 36.0 + (n / 150) * 0.02);
    }
}
