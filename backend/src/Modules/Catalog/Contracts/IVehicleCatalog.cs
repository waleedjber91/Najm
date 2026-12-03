using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Catalog.Contracts;

public sealed record VehicleSpec(Guid VehicleCategoryId, Guid MakeId, Guid ModelId, Guid ColorId);

/// <summary>Catalog lookups that other modules (Customers, later Bookings) may use.</summary>
public interface IVehicleCatalog
{
    /// <summary>
    /// Checks the references exist and the model belongs to the make. New selections must be active;
    /// values unchanged from <paramref name="current"/> stay valid even if an admin has since deactivated them.
    /// </summary>
    Task<Error?> ValidateAsync(VehicleSpec spec, VehicleSpec? current, CancellationToken ct);

    /// <summary>Bilingual names for any vehicle category, make, model or color ids.</summary>
    Task<IReadOnlyDictionary<Guid, LocalizedText>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
