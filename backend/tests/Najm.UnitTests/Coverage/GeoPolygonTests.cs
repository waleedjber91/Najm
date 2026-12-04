using Najm.Modules.Coverage.Application;
using Najm.Modules.Coverage.Domain;

namespace Najm.UnitTests.Coverage;

public class GeoPolygonTests
{
    // Rough box around Abdoun/Sweifieh, Amman.
    private static readonly List<GeoPoint> Square =
    [
        new(31.94, 35.85),
        new(31.94, 35.90),
        new(31.98, 35.90),
        new(31.98, 35.85),
    ];

    // U-shape: the notch (31.955–31.965 lat, 35.865–35.885 lng from the top) is outside.
    private static readonly List<GeoPoint> UShape =
    [
        new(31.94, 35.85),
        new(31.94, 35.90),
        new(31.98, 35.90),
        new(31.98, 35.885),
        new(31.955, 35.885),
        new(31.955, 35.865),
        new(31.98, 35.865),
        new(31.98, 35.85),
    ];

    [Theory]
    [InlineData(31.96, 35.87, true)]
    [InlineData(31.941, 35.851, true)]
    [InlineData(31.93, 35.87, false)]
    [InlineData(31.96, 35.95, false)]
    public void Square_contains_only_inside_points(double lat, double lng, bool expected)
    {
        Assert.Equal(expected, GeoPolygon.Contains(Square, new GeoPoint(lat, lng)));
    }

    [Theory]
    [InlineData(31.97, 35.875, false)] // inside the notch
    [InlineData(31.97, 35.855, true)]  // left arm
    [InlineData(31.97, 35.895, true)]  // right arm
    [InlineData(31.945, 35.875, true)] // base
    public void Concave_polygon_excludes_notch(double lat, double lng, bool expected)
    {
        Assert.Equal(expected, GeoPolygon.Contains(UShape, new GeoPoint(lat, lng)));
    }

    [Fact]
    public void Boundary_with_closing_point_is_accepted_and_trimmed()
    {
        var closed = Square.Append(Square[0]).ToList();

        var normalized = CoverageService.NormalizeBoundary(closed);

        Assert.NotNull(normalized);
        Assert.Equal(4, normalized.Count);
    }

    [Fact]
    public void Too_few_points_are_rejected() =>
        Assert.Null(CoverageService.NormalizeBoundary(Square.Take(2).ToList()));

    [Fact]
    public void Collinear_points_are_rejected() =>
        Assert.Null(CoverageService.NormalizeBoundary([new(31.9, 35.8), new(31.95, 35.85), new(32.0, 35.9)]));

    [Fact]
    public void Points_outside_jordan_are_rejected()
    {
        // Latitude/longitude swapped by mistake.
        var swapped = Square.Select(p => new GeoPoint(p.Longitude, p.Latitude)).ToList();

        Assert.Null(CoverageService.NormalizeBoundary(swapped));
    }
}
