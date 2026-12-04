using System.Text;
using Microsoft.Extensions.Time.Testing;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Storage;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Payments.Domain;

namespace Najm.UnitTests.Execution;

public class StorageAndGeoTests
{
    [Fact]
    public void Distance_in_metres_matches_known_values()
    {
        // 0.001° of latitude ≈ 111 m everywhere.
        Assert.InRange(GeoMath.DistanceMeters(31.95, 35.87, 31.951, 35.87), 110, 112);
        Assert.Equal(0, GeoMath.DistanceMeters(31.95, 35.87, 31.95, 35.87), 6);
        // Amman (Abdali) → Zarqa ≈ 20 km.
        Assert.InRange(GeoMath.DistanceMeters(31.963, 35.910, 32.072, 36.088), 19_500, 21_500);
        Assert.False(GeoMath.IsValid(91, 0));
        Assert.False(GeoMath.IsValid(double.NaN, 0));
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "image/png")]
    public void Images_are_recognised_by_content(byte[] header, string expected) =>
        Assert.Equal(expected, ImageSniffer.Detect(header)?.ContentType);

    [Fact]
    public void Heic_and_webp_are_recognised_and_other_content_is_rejected()
    {
        Assert.Equal("image/heic", ImageSniffer.Detect([0, 0, 0, 0x18, .. "ftypheic"u8])?.ContentType);
        Assert.Equal("image/webp", ImageSniffer.Detect([.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8])?.ContentType);
        Assert.Null(ImageSniffer.Detect("<svg></svg>"u8));
        Assert.Null(ImageSniffer.Detect("%PDF-1.7"u8));
        Assert.Null(ImageSniffer.Detect([0, 0, 0, 0x18, .. "ftypmp42"u8]));
    }

    [Theory]
    [InlineData("bookings/abc/def.jpg", true)]
    [InlineData("../etc/passwd", false)]
    [InlineData("bookings//x.jpg", false)]
    [InlineData("bookings/../x.jpg", false)]
    [InlineData("/absolute.jpg", false)]
    [InlineData("Upper.jpg", false)]
    [InlineData("", false)]
    public void File_keys_are_restricted(string key, bool valid) => Assert.Equal(valid, FileKeys.IsValid(key));

    [Fact]
    public void Signed_urls_expire_and_reject_tampering()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 10, 0, 0, TimeSpan.Zero));
        var urls = new SignedFileUrls(Encoding.UTF8.GetBytes("unit-test-signing-key-0123456789abcdef"), clock);
        var url = urls.Create("bookings/a/b.jpg", TimeSpan.FromMinutes(10));
        var query = url.Split('?')[1].Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => p[1]);
        var expires = long.Parse(query["expires"], System.Globalization.CultureInfo.InvariantCulture);

        Assert.StartsWith("/api/v1/files/bookings/a/b.jpg?", url, StringComparison.Ordinal);
        Assert.True(urls.IsValid("bookings/a/b.jpg", expires, query["sig"]));
        Assert.False(urls.IsValid("bookings/a/c.jpg", expires, query["sig"]));
        Assert.False(urls.IsValid("bookings/a/b.jpg", expires + 60, query["sig"]));
        Assert.False(urls.IsValid("bookings/a/b.jpg", expires, null));

        clock.Advance(TimeSpan.FromMinutes(11));
        Assert.False(urls.IsValid("bookings/a/b.jpg", expires, query["sig"]));
    }

    [Fact]
    public async Task Local_storage_round_trips_and_stays_inside_its_root()
    {
        var root = Path.Combine(Path.GetTempPath(), "najm-unit-" + Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalFileStorage(root);
            await storage.SaveAsync("bookings/x/y.jpg", new MemoryStream([1, 2, 3]), CancellationToken.None);
            await using (var stream = await storage.OpenReadAsync("bookings/x/y.jpg", CancellationToken.None))
            {
                Assert.NotNull(stream);
                var copy = new MemoryStream();
                await stream.CopyToAsync(copy);
                Assert.Equal(new byte[] { 1, 2, 3 }, copy.ToArray());
            }

            await storage.DeleteAsync("bookings/x/y.jpg", CancellationToken.None);
            Assert.Null(await storage.OpenReadAsync("bookings/x/y.jpg", CancellationToken.None));
            await Assert.ThrowsAsync<ArgumentException>(() => storage.SaveAsync("../escape.jpg", new MemoryStream(), CancellationToken.None));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Service_settings_defaults_are_valid_and_ranges_enforced()
    {
        var defaults = ServiceSettings.CreateDefault(DateTimeOffset.UnixEpoch).Values;
        Assert.True(ServiceSettings.IsValid(defaults));
        Assert.Equal(100, defaults.ArrivalRadiusMeters);
        Assert.False(ServiceSettings.IsValid(defaults with { ArrivalRadiusMeters = 10 }));
        Assert.False(ServiceSettings.IsValid(defaults with { MinBeforePhotos = 5, MaxPhotosPerKind = 4 }));
        Assert.True(ServiceSettings.IsValid(defaults with { MinBeforePhotos = 0, MinAfterPhotos = 0 }));
    }

    [Fact]
    public void Receipt_numbers_carry_the_date_and_are_random()
    {
        var now = new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
        var numbers = Enumerable.Range(0, 200).Select(_ => ReceiptNumbers.New(now)).ToList();
        Assert.All(numbers, n => Assert.Matches("^R261205-[A-HJ-NP-Z2-9]{5}$", n));
        Assert.True(numbers.Distinct().Count() > 190);
    }
}
