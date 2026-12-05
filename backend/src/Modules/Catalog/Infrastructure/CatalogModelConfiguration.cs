using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Infrastructure;

internal sealed class CatalogModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "catalog";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ServiceCategory>(e => ConfigureLookup(e, "service_categories"));
        modelBuilder.Entity<VehicleCategory>(e => ConfigureLookup(e, "vehicle_categories"));
        modelBuilder.Entity<VehicleMake>(e =>
        {
            ConfigureLookup(e, "vehicle_makes");
            e.Property(m => m.LogoKey).HasMaxLength(VehicleMake.MaxLogoKeyLength);
            e.Ignore(m => m.LogoUrl);
        });
        modelBuilder.Entity<VehicleColor>(e => ConfigureLookup(e, "vehicle_colors"));
        modelBuilder.Entity<VehicleModel>(e =>
        {
            ConfigureLookup(e, "vehicle_models");
            e.HasIndex(m => m.MakeId);
            e.HasOne<VehicleMake>().WithMany().HasForeignKey(m => m.MakeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ServicePackage>(e =>
        {
            ConfigureOffering(e, "service_packages", "package_prices", "PackageId");
            e.Property(p => p.ImageUrl).HasMaxLength(500);
            e.HasOne<ServiceCategory>().WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.Property(p => p.Features)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => JsonSerializer.Deserialize<List<PackageFeature>>(v, JsonOptions) ?? new List<PackageFeature>(),
                    new ValueComparer<List<PackageFeature>>(
                        (a, b) => (a ?? new List<PackageFeature>()).SequenceEqual(b ?? new List<PackageFeature>()),
                        v => v.Aggregate(0, (hash, f) => HashCode.Combine(hash, f.GetHashCode())),
                        v => v.ToList()));
        });

        modelBuilder.Entity<ServiceExtra>(e => ConfigureOffering(e, "service_extras", "extra_prices", "ExtraId"));
    }

    private static void ConfigureLookup<T>(EntityTypeBuilder<T> e, string table) where T : LookupItem
    {
        e.ToTable(table, Schema);
        e.HasKey(x => x.Id);
        e.Property(x => x.NameEn).HasMaxLength(100);
        e.Property(x => x.NameAr).HasMaxLength(100);
        e.Ignore(x => x.Name);
    }

    private static void ConfigureOffering<T>(EntityTypeBuilder<T> e, string table, string priceTable, string ownerKey)
        where T : ServiceOffering
    {
        e.ToTable(table, Schema);
        e.HasKey(x => x.Id);
        e.Property(x => x.NameEn).HasMaxLength(100);
        e.Property(x => x.NameAr).HasMaxLength(100);
        e.Property(x => x.DescriptionEn).HasMaxLength(1000);
        e.Property(x => x.DescriptionAr).HasMaxLength(1000);
        e.OwnsMany(x => x.Prices, price =>
        {
            price.ToTable(priceTable, Schema);
            price.WithOwner().HasForeignKey(ownerKey);
            price.HasKey(ownerKey, nameof(VehiclePrice.VehicleCategoryId));
            price.Property(p => p.Price).HasPrecision(10, 3);
            price.HasOne<VehicleCategory>().WithMany().HasForeignKey(p => p.VehicleCategoryId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
