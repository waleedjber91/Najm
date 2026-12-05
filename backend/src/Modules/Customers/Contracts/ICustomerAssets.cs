using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Customers.Contracts;

/// <summary>A customer's vehicle with catalog names resolved, as Bookings snapshots it.</summary>
public sealed record CustomerVehicleInfo(
    Guid Id,
    Guid VehicleCategoryId,
    LocalizedText Category,
    LocalizedText Make,
    LocalizedText Model,
    LocalizedText Color,
    int Year,
    string PlateNumber,
    Guid MakeId);

public sealed record CustomerAddressInfo(
    Guid Id,
    string Label,
    double Latitude,
    double Longitude,
    string? Street,
    string? BuildingNumber,
    string? Floor,
    string? Apartment,
    string? Landmark,
    string? AccessInstructions,
    string? GateCode,
    string? ParkingDetails);

public sealed record CustomerProfileInfo(Guid UserId, string? FullName, string PreferredLanguage);

/// <summary>Read access to customer data for Bookings. Only active (not removed) vehicles and addresses are returned.</summary>
public interface ICustomerAssets
{
    Task<IReadOnlyList<CustomerVehicleInfo>> GetVehiclesAsync(Guid customerId, IReadOnlyCollection<Guid> vehicleIds, CancellationToken ct);

    Task<CustomerAddressInfo?> GetAddressAsync(Guid customerId, Guid addressId, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, CustomerProfileInfo>> GetProfilesAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken ct);

    /// <summary>Customers whose full name contains the text (case-insensitive).</summary>
    Task<IReadOnlyList<Guid>> FindByNameAsync(string name, int limit, CancellationToken ct);
}
