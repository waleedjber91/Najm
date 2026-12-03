using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Catalog.Contracts;

public enum QuoteLineKind
{
    Package,
    Extra,
}

public sealed record QuoteLine(QuoteLineKind Kind, Guid ItemId, LocalizedText Name, decimal Price, int DurationMinutes);

/// <summary>Current price and duration of a package plus extras for one vehicle category.</summary>
public sealed record ServiceQuote(Guid VehicleCategoryId, IReadOnlyList<QuoteLine> Lines)
{
    public decimal TotalPrice => Lines.Sum(l => l.Price);

    public int TotalDurationMinutes => Lines.Sum(l => l.DurationMinutes);
}

/// <summary>Used by Scheduling (slot length) and Bookings (price/duration snapshot).</summary>
public interface IServiceQuoter
{
    /// <summary>Fails if the package or any extra is inactive or not priced for the vehicle category.</summary>
    Task<Result<ServiceQuote>> QuoteAsync(
        Guid vehicleCategoryId, Guid packageId, IReadOnlyCollection<Guid> extraIds, CancellationToken ct);
}
