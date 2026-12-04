using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Coverage.Contracts;

public sealed record ServiceAreaMatch(Guid ServiceAreaId, LocalizedText Name);

/// <summary>Used by other modules (availability, bookings) to check a location is served.</summary>
public interface ICoverageService
{
    /// <summary>The active service area containing the location, or null if it is not covered.</summary>
    Task<ServiceAreaMatch?> FindAreaAsync(double latitude, double longitude, CancellationToken ct);
}
