namespace Najm.Modules.Coverage.Domain;

public sealed record GeoPoint(double Latitude, double Longitude);

public static class GeoPolygon
{
    /// <summary>
    /// Ray-casting point-in-polygon test on latitude/longitude. Accurate enough for city-scale
    /// service areas; not intended for areas crossing the antimeridian or poles.
    /// </summary>
    public static bool Contains(IReadOnlyList<GeoPoint> ring, GeoPoint point)
    {
        var inside = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            var a = ring[i];
            var b = ring[j];
            var crosses = (a.Latitude > point.Latitude) != (b.Latitude > point.Latitude)
                          && point.Longitude < ((b.Longitude - a.Longitude) * (point.Latitude - a.Latitude)
                                                / (b.Latitude - a.Latitude)) + a.Longitude;
            if (crosses)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    /// <summary>Absolute area in squared degrees (shoelace formula); used to reject degenerate polygons.</summary>
    public static double Area(IReadOnlyList<GeoPoint> ring)
    {
        double sum = 0;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            sum += (ring[j].Longitude * ring[i].Latitude) - (ring[i].Longitude * ring[j].Latitude);
        }

        return Math.Abs(sum) / 2;
    }
}

/// <summary>An area where Najm operates, defined by a polygon boundary. Admins activate/deactivate areas.</summary>
public sealed class ServiceArea
{
    private ServiceArea() { }

    public Guid Id { get; private set; }

    public string NameEn { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    /// <summary>Polygon vertices in order (not closed: the last point connects back to the first).</summary>
    public List<GeoPoint> Boundary { get; private set; } = [];

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool Contains(GeoPoint point) => GeoPolygon.Contains(Boundary, point);

    public static ServiceArea Create(string nameEn, string nameAr, IReadOnlyList<GeoPoint> boundary, bool isActive, DateTimeOffset now)
    {
        var area = new ServiceArea { Id = Guid.CreateVersion7(now), CreatedAt = now };
        area.Update(nameEn, nameAr, boundary, isActive, now);
        return area;
    }

    public void Update(string nameEn, string nameAr, IReadOnlyList<GeoPoint> boundary, bool isActive, DateTimeOffset now)
    {
        NameEn = nameEn;
        NameAr = nameAr;
        Boundary = [.. boundary];
        IsActive = isActive;
        UpdatedAt = now;
    }
}
