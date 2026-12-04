using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Coverage.Contracts;
using Najm.Modules.Coverage.Domain;

namespace Najm.Modules.Coverage.Application;

public static class CoverageErrors
{
    public const int MaxVertices = 500;

    public static readonly Error NotFound = new(
        "coverage.not_found", ErrorType.NotFound,
        new("The service area was not found.", "منطقة الخدمة غير موجودة."));

    public static readonly Error NameInvalid = new(
        "coverage.name_invalid", ErrorType.Validation,
        new("English and Arabic names are required (up to 100 characters).", "الاسم بالإنجليزية والعربية مطلوب (حتى 100 حرف)."));

    public static readonly Error BoundaryInvalid = new(
        "coverage.boundary_invalid", ErrorType.Validation,
        new($"The boundary needs 3–{MaxVertices} points inside Jordan forming a non-empty area.",
            $"يجب أن يتكون الحد من 3 إلى {MaxVertices} نقطة داخل الأردن وتشكّل مساحة غير فارغة."));

    public static readonly Error LocationInvalid = new(
        "coverage.location_invalid", ErrorType.Validation,
        new("Latitude must be between -90 and 90 and longitude between -180 and 180.",
            "يجب أن يكون خط العرض بين -90 و 90 وخط الطول بين -180 و 180."));
}

public sealed record ServiceAreaInput(string? NameEn, string? NameAr, IReadOnlyList<GeoPoint>? Boundary, bool IsActive);

public sealed class CoverageService(NajmDbContext db, TimeProvider clock) : ICoverageService
{
    // Generous bounding box around Jordan; catches swapped latitude/longitude and typos.
    private const double MinLatitude = 29.0, MaxLatitude = 33.5, MinLongitude = 34.8, MaxLongitude = 39.5;

    public static bool IsValidLocation(double latitude, double longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180
        && !double.IsNaN(latitude) && !double.IsNaN(longitude);

    public async Task<ServiceAreaMatch?> FindAreaAsync(double latitude, double longitude, CancellationToken ct)
    {
        // Few areas exist, so an in-memory polygon test is simpler than PostGIS and fast enough.
        var point = new GeoPoint(latitude, longitude);
        var areas = await db.Set<ServiceArea>().AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(ct);

        var match = areas.FirstOrDefault(a => a.Contains(point));
        return match is null ? null : new ServiceAreaMatch(match.Id, new LocalizedText(match.NameEn, match.NameAr));
    }

    public Task<List<ServiceArea>> ListAsync(CancellationToken ct) =>
        db.Set<ServiceArea>().AsNoTracking().OrderBy(a => a.NameEn).ToListAsync(ct);

    public Task<ServiceArea?> FindAsync(Guid id, CancellationToken ct) =>
        db.Set<ServiceArea>().AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);

    public async Task<Result<ServiceArea>> SaveAsync(Guid? id, ServiceAreaInput input, CancellationToken ct)
    {
        ServiceArea? area = null;
        if (id is not null)
        {
            area = await db.Set<ServiceArea>().SingleOrDefaultAsync(a => a.Id == id, ct);
            if (area is null)
            {
                return CoverageErrors.NotFound;
            }
        }

        var nameEn = input.NameEn?.Trim() ?? string.Empty;
        var nameAr = input.NameAr?.Trim() ?? string.Empty;
        if (nameEn.Length is 0 or > 100 || nameAr.Length is 0 or > 100)
        {
            return CoverageErrors.NameInvalid;
        }

        var boundary = NormalizeBoundary(input.Boundary);
        if (boundary is null)
        {
            return CoverageErrors.BoundaryInvalid;
        }

        var now = clock.GetUtcNow();
        if (area is null)
        {
            area = ServiceArea.Create(nameEn, nameAr, boundary, input.IsActive, now);
            db.Add(area);
        }
        else
        {
            area.Update(nameEn, nameAr, boundary, input.IsActive, now);
        }

        await db.SaveChangesAsync(ct);
        return area;
    }

    /// <summary>Drops a repeated closing point, then checks count, Jordan bounds and non-zero area.</summary>
    public static List<GeoPoint>? NormalizeBoundary(IReadOnlyList<GeoPoint>? boundary)
    {
        if (boundary is null)
        {
            return null;
        }

        var points = boundary.ToList();
        if (points.Count > 1 && points[0] == points[^1])
        {
            points.RemoveAt(points.Count - 1);
        }

        var valid = points.Count is >= 3 and <= CoverageErrors.MaxVertices
                    && points.All(p => p is not null
                                       && p.Latitude is >= MinLatitude and <= MaxLatitude
                                       && p.Longitude is >= MinLongitude and <= MaxLongitude)
                    && GeoPolygon.Area(points) > 1e-8;

        return valid ? points : null;
    }
}
