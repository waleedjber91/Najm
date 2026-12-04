using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Domain;

namespace Najm.Modules.Bookings.Infrastructure;

internal sealed class BookingsModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "bookings";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookingGroup>(group =>
        {
            group.ToTable("booking_groups", Schema);
            group.HasKey(g => g.Id);
            group.Property(g => g.Id).ValueGeneratedNever();
            group.Property(g => g.IdempotencyKey).HasMaxLength(100);
            group.HasIndex(g => new { g.CustomerId, g.IdempotencyKey })
                .IsUnique()
                .HasFilter("idempotency_key IS NOT NULL")
                .HasDatabaseName("ux_booking_groups_customer_idempotency_key");
        });

        modelBuilder.Entity<Booking>(booking =>
        {
            booking.ToTable("bookings", Schema);
            booking.HasKey(b => b.Id);
            booking.Property(b => b.Id).ValueGeneratedNever();
            booking.Ignore(b => b.Time);
            booking.Ignore(b => b.IsActive);
            booking.Property(b => b.Reference).HasMaxLength(BookingReference.Length);
            booking.HasIndex(b => b.Reference).IsUnique();
            booking.Property(b => b.PlateNumber).HasMaxLength(20);
            booking.Property(b => b.Status).HasConversion<string>().HasMaxLength(30);
            booking.Property(b => b.PaymentStatus).HasConversion<string>().HasMaxLength(20);
            booking.Property(b => b.TotalPrice).HasPrecision(10, 3);
            booking.Property(b => b.Subtotal).HasPrecision(10, 3);
            booking.Property(b => b.DiscountAmount).HasPrecision(10, 3);
            booking.Property(b => b.CouponCode).HasMaxLength(20);
            booking.Property(b => b.AttentionReason).HasMaxLength(100);
            booking.Property(b => b.CustomerNotes).HasMaxLength(500);
            booking.Property(b => b.CancellationReason).HasMaxLength(300);
            booking.Property(b => b.Version).IsRowVersion();
            Json(booking.Property(b => b.Vehicle));
            Json(booking.Property(b => b.ServiceAreaName));
            Json(booking.Property(b => b.Location));
            booking.Property(b => b.Arrival).HasColumnType("jsonb").HasConversion(
                v => v == null ? null : JsonSerializer.Serialize(v, JsonOptions),
                v => v == null ? null : JsonSerializer.Deserialize<ArrivalCheck>(v, JsonOptions),
                new ValueComparer<ArrivalCheck?>((a, b) => Equals(a, b), v => v == null ? 0 : v.GetHashCode(), v => v));
            booking.Property(b => b.Lines)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => JsonSerializer.Deserialize<List<BookingLine>>(v, JsonOptions) ?? new List<BookingLine>(),
                    new ValueComparer<List<BookingLine>>(
                        (a, b) => (a ?? new List<BookingLine>()).SequenceEqual(b ?? new List<BookingLine>()),
                        v => v.Aggregate(0, (hash, line) => HashCode.Combine(hash, line.GetHashCode())),
                        v => v.ToList()));

            booking.HasMany(b => b.StatusHistory).WithOne().HasForeignKey(c => c.BookingId).OnDelete(DeleteBehavior.Cascade);
            booking.Navigation(b => b.StatusHistory).HasField("_statusHistory");
            booking.HasMany(b => b.AssignmentHistory).WithOne().HasForeignKey(c => c.BookingId).OnDelete(DeleteBehavior.Cascade);
            booking.Navigation(b => b.AssignmentHistory).HasField("_assignmentHistory");

            booking.HasOne<BookingGroup>().WithMany().HasForeignKey(b => b.GroupId).OnDelete(DeleteBehavior.Restrict);
            booking.HasIndex(b => new { b.CustomerId, b.StartsAt });
            booking.HasIndex(b => new { b.EmployeeId, b.StartsAt });
            booking.HasIndex(b => b.StartsAt);
            booking.HasIndex(b => b.GroupId);
            booking.HasIndex(b => b.NeedsAttention).HasFilter("needs_attention");
        });

        modelBuilder.Entity<BookingPhoto>(photo =>
        {
            photo.ToTable("booking_photos", Schema);
            photo.HasKey(p => p.Id);
            photo.Property(p => p.Id).ValueGeneratedNever();
            photo.Property(p => p.Kind).HasConversion<string>().HasMaxLength(10);
            photo.Property(p => p.StorageKey).HasMaxLength(200);
            photo.Property(p => p.ContentType).HasMaxLength(50);
            photo.HasOne<Booking>().WithMany().HasForeignKey(p => p.BookingId).OnDelete(DeleteBehavior.Cascade);
            photo.HasIndex(p => new { p.BookingId, p.Kind });
        });

        modelBuilder.Entity<ServiceRating>(rating =>
        {
            rating.ToTable("service_ratings", Schema);
            rating.HasKey(r => r.Id);
            rating.Property(r => r.Id).ValueGeneratedNever();
            rating.Property(r => r.Comment).HasMaxLength(ServiceRating.MaxCommentLength);
            rating.HasOne<Booking>().WithOne().HasForeignKey<ServiceRating>(r => r.BookingId).OnDelete(DeleteBehavior.Cascade);
            rating.HasIndex(r => r.BookingId).IsUnique();
            rating.HasIndex(r => r.CreatedAt);
            rating.HasIndex(r => new { r.EmployeeId, r.CreatedAt });
            rating.ToTable(t => t.HasCheckConstraint("ck_service_ratings_score", "score BETWEEN 1 AND 5"));
        });

        modelBuilder.Entity<ServiceSettings>(settings =>
        {
            settings.ToTable("service_settings", Schema);
            settings.HasKey(s => s.Id);
            settings.Property(s => s.Id).ValueGeneratedNever();
            settings.Ignore(s => s.Values);
        });

        modelBuilder.Entity<BookingStatusChange>(change =>
        {
            change.ToTable("booking_status_history", Schema);
            change.HasKey(c => c.Id);
            change.Property(c => c.Id).ValueGeneratedNever();
            change.Property(c => c.FromStatus).HasConversion<string>().HasMaxLength(30);
            change.Property(c => c.ToStatus).HasConversion<string>().HasMaxLength(30);
            change.Property(c => c.ActorRole).HasConversion<string>().HasMaxLength(20);
            change.Property(c => c.Reason).HasMaxLength(300);
        });

        modelBuilder.Entity<BookingAssignmentChange>(change =>
        {
            change.ToTable("booking_assignment_history", Schema);
            change.HasKey(c => c.Id);
            change.Property(c => c.Id).ValueGeneratedNever();
            change.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
            change.Property(c => c.ActorRole).HasConversion<string>().HasMaxLength(20);
            change.Property(c => c.Reason).HasMaxLength(300);
        });
    }

    private static void Json<T>(PropertyBuilder<T> property)
        where T : class =>
        property
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<T>(v, JsonOptions)!,
                new ValueComparer<T>((a, b) => Equals(a, b), v => v.GetHashCode(), v => v));
}
