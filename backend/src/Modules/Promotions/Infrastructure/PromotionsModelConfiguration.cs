using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Promotions.Domain;

namespace Najm.Modules.Promotions.Infrastructure;

internal sealed class PromotionsModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "promotions";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Coupon>(c =>
        {
            c.ToTable("coupons", Schema);
            c.HasKey(x => x.Id);
            c.Property(x => x.Id).ValueGeneratedNever();
            c.Property(x => x.Code).HasMaxLength(20);
            c.HasIndex(x => x.Code).IsUnique();
            c.Property(x => x.DiscountType).HasConversion<string>().HasMaxLength(20);
            c.Property(x => x.Value).HasPrecision(10, 3);
            c.Property(x => x.MaxDiscount).HasPrecision(10, 3);
            c.Property(x => x.MinSubtotal).HasPrecision(10, 3);
            c.Property(x => x.Version).IsRowVersion();
            c.Property(x => x.Description).HasColumnType("jsonb").HasConversion(
                v => v == null ? null : JsonSerializer.Serialize(v, JsonOptions),
                v => v == null ? null : JsonSerializer.Deserialize<LocalizedText>(v, JsonOptions),
                new ValueComparer<LocalizedText?>((a, b) => Equals(a, b), v => v == null ? 0 : v.GetHashCode(), v => v));
        });

        modelBuilder.Entity<CouponRedemption>(r =>
        {
            r.ToTable("coupon_redemptions", Schema);
            r.HasKey(x => x.Id);
            r.Property(x => x.Id).ValueGeneratedNever();
            r.Property(x => x.Code).HasMaxLength(20);
            r.Property(x => x.Discount).HasPrecision(10, 3);
            r.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Restrict);
            r.HasIndex(x => new { x.CouponId, x.CustomerId });
            r.HasIndex(x => x.OrderId);
        });
    }
}
