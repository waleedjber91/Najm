using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Customers.Domain;

namespace Najm.Modules.Customers.Infrastructure;

internal sealed class CustomersModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "customers";

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomerProfile>(profile =>
        {
            profile.ToTable("customer_profiles", Schema);
            profile.HasKey(p => p.UserId);
            profile.Property(p => p.UserId).ValueGeneratedNever();
            profile.Property(p => p.FullName).HasMaxLength(100);
            profile.Property(p => p.Email).HasMaxLength(254);
            profile.Property(p => p.PreferredLanguage).HasMaxLength(5);
        });

        modelBuilder.Entity<CustomerAddress>(address =>
        {
            address.ToTable("customer_addresses", Schema);
            address.HasKey(a => a.Id);
            address.Property(a => a.Label).HasMaxLength(50);
            address.Property(a => a.Street).HasMaxLength(100);
            address.Property(a => a.BuildingNumber).HasMaxLength(100);
            address.Property(a => a.Floor).HasMaxLength(100);
            address.Property(a => a.Apartment).HasMaxLength(100);
            address.Property(a => a.Landmark).HasMaxLength(100);
            address.Property(a => a.AccessInstructions).HasMaxLength(500);
            address.Property(a => a.GateCode).HasMaxLength(100);
            address.Property(a => a.ParkingDetails).HasMaxLength(100);
            address.HasIndex(a => a.CustomerId);
            // At most one default among a customer's active addresses.
            address.HasIndex(a => a.CustomerId, "ux_customer_addresses_default")
                .HasDatabaseName("ux_customer_addresses_default")
                .IsUnique()
                .HasFilter("is_default AND removed_at IS NULL");
        });

        modelBuilder.Entity<CustomerVehicle>(vehicle =>
        {
            vehicle.ToTable("customer_vehicles", Schema);
            vehicle.HasKey(v => v.Id);
            vehicle.Property(v => v.PlateNumber).HasMaxLength(PlateNumber.MaxLength);
            vehicle.Ignore(v => v.Spec);
            vehicle.HasIndex(v => new { v.CustomerId, v.PlateNumber })
                .IsUnique()
                .HasFilter("removed_at IS NULL");
            vehicle.HasIndex(v => v.CustomerId, "ux_customer_vehicles_default")
                .HasDatabaseName("ux_customer_vehicles_default")
                .IsUnique()
                .HasFilter("is_default AND removed_at IS NULL");
        });
    }
}
