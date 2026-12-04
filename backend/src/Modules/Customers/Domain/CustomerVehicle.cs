using System.Text;
using Najm.BuildingBlocks.Domain;
using Najm.Modules.Catalog.Contracts;

namespace Najm.Modules.Customers.Domain;

/// <summary>
/// Flexible Jordanian plate handling: accepts Arabic or English digits and letters with spaces, dashes or
/// slashes as separators. Normalized form uses ASCII digits, upper case and single '-' separators,
/// e.g. "١٢ - ٣٤٥٦٧" → "12-34567". No hard-coded format rules.
/// </summary>
public static class PlateNumber
{
    public const int MaxLength = 20;

    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var builder = new StringBuilder();
        var pendingSeparator = false;
        foreach (var ch in TextNormalization.ToAsciiDigits(input.Trim()).ToUpperInvariant())
        {
            if (char.IsWhiteSpace(ch) || ch is '-' or '/' or '‎' or '‏')
            {
                pendingSeparator = builder.Length > 0;
                continue;
            }

            if (!char.IsAsciiDigit(ch) && !char.IsLetter(ch))
            {
                return false;
            }

            if (pendingSeparator)
            {
                builder.Append('-');
                pendingSeparator = false;
            }

            builder.Append(ch);
        }

        var value = builder.ToString();
        if (value.Length is < 2 or > MaxLength || !value.Any(char.IsAsciiDigit))
        {
            return false;
        }

        normalized = value;
        return true;
    }
}

/// <summary>A customer's car. Removal is soft; bookings will keep their own vehicle snapshot.</summary>
public sealed class CustomerVehicle
{
    private CustomerVehicle() { }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid VehicleCategoryId { get; private set; }

    public Guid MakeId { get; private set; }

    public Guid ModelId { get; private set; }

    public Guid ColorId { get; private set; }

    public int Year { get; private set; }

    /// <summary>Normalized plate (see <see cref="Domain.PlateNumber"/>); unique per customer among active vehicles.</summary>
    public string PlateNumber { get; private set; } = null!;

    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public VehicleSpec Spec => new(VehicleCategoryId, MakeId, ModelId, ColorId);

    public static CustomerVehicle Create(Guid customerId, VehicleSpec spec, int year, string plateNumber, DateTimeOffset now)
    {
        var vehicle = new CustomerVehicle { Id = Guid.CreateVersion7(now), CustomerId = customerId, CreatedAt = now };
        vehicle.Update(spec, year, plateNumber, now);
        return vehicle;
    }

    public void Update(VehicleSpec spec, int year, string plateNumber, DateTimeOffset now)
    {
        VehicleCategoryId = spec.VehicleCategoryId;
        MakeId = spec.MakeId;
        ModelId = spec.ModelId;
        ColorId = spec.ColorId;
        Year = year;
        PlateNumber = plateNumber;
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
