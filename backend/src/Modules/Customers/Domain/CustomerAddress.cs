namespace Najm.Modules.Customers.Domain;

public sealed record AddressDetails(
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

/// <summary>
/// A saved service location (Home, Work, …). Removal is soft so later booking snapshots and history stay intact.
/// Bookings copy the address at booking time; they never point at a live address row.
/// </summary>
public sealed class CustomerAddress
{
    private CustomerAddress() { }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public string Label { get; private set; } = null!;

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public string? Street { get; private set; }

    public string? BuildingNumber { get; private set; }

    public string? Floor { get; private set; }

    public string? Apartment { get; private set; }

    public string? Landmark { get; private set; }

    public string? AccessInstructions { get; private set; }

    public string? GateCode { get; private set; }

    public string? ParkingDetails { get; private set; }

    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public static CustomerAddress Create(Guid customerId, AddressDetails details, DateTimeOffset now)
    {
        var address = new CustomerAddress { Id = Guid.CreateVersion7(now), CustomerId = customerId, CreatedAt = now };
        address.Update(details, now);
        return address;
    }

    public void Update(AddressDetails details, DateTimeOffset now)
    {
        Label = details.Label;
        Latitude = details.Latitude;
        Longitude = details.Longitude;
        Street = details.Street;
        BuildingNumber = details.BuildingNumber;
        Floor = details.Floor;
        Apartment = details.Apartment;
        Landmark = details.Landmark;
        AccessInstructions = details.AccessInstructions;
        GateCode = details.GateCode;
        ParkingDetails = details.ParkingDetails;
        UpdatedAt = now;
    }

    public void SetDefault(bool isDefault) => IsDefault = isDefault;

    public void Remove(DateTimeOffset now)
    {
        RemovedAt = now;
        IsDefault = false;
        UpdatedAt = now;
    }
}
