using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Payments.Domain;

namespace Najm.Modules.Payments.Infrastructure;

internal sealed class PaymentsModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "payments";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CashPayment>(payment =>
        {
            payment.ToTable("cash_payments", Schema);
            payment.HasKey(p => p.Id);
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property(p => p.BookingReference).HasMaxLength(20);
            payment.Property(p => p.Amount).HasPrecision(10, 3);
            payment.Property(p => p.Currency).HasMaxLength(3);
            payment.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
            payment.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            payment.Property(p => p.RecordedBy).HasConversion<string>().HasMaxLength(20);
            payment.Property(p => p.Note).HasMaxLength(300);
            payment.Property(p => p.VoidReason).HasMaxLength(300);
            payment.Property(p => p.IdempotencyKey).HasMaxLength(100);
            payment.Property(p => p.ReceiptNumber).HasMaxLength(20);
            payment.Property(p => p.Version).IsRowVersion();
            payment.HasIndex(p => p.ReceiptNumber).IsUnique();
            // At most one confirmed payment per booking.
            payment.HasIndex(p => p.BookingId)
                .IsUnique()
                .HasFilter("status = 'Confirmed'")
                .HasDatabaseName("ux_cash_payments_booking_confirmed");
            payment.HasIndex(p => new { p.RecordedByUserId, p.IdempotencyKey })
                .IsUnique()
                .HasFilter("idempotency_key IS NOT NULL")
                .HasDatabaseName("ux_cash_payments_recorded_by_idempotency_key");
            payment.HasIndex(p => p.CollectedAt);
            payment.HasIndex(p => new { p.EmployeeId, p.CollectedAt });
        });

        modelBuilder.Entity<PaymentAdjustment>(adjustment =>
        {
            adjustment.ToTable("payment_adjustments", Schema);
            adjustment.HasKey(a => a.Id);
            adjustment.Property(a => a.Id).ValueGeneratedNever();
            adjustment.Property(a => a.Kind).HasConversion<string>().HasMaxLength(20);
            adjustment.Property(a => a.Amount).HasPrecision(10, 3);
            adjustment.Property(a => a.Reason).HasMaxLength(300);
            adjustment.HasOne<CashPayment>().WithMany().HasForeignKey(a => a.PaymentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PaymentReceipt>(receipt =>
        {
            receipt.ToTable("payment_receipts", Schema);
            receipt.HasKey(r => r.Id);
            receipt.Property(r => r.Id).ValueGeneratedNever();
            receipt.Property(r => r.ReceiptNumber).HasMaxLength(20);
            receipt.HasIndex(r => r.ReceiptNumber).IsUnique();
            receipt.HasIndex(r => r.PaymentId).IsUnique();
            receipt.HasIndex(r => new { r.BookingId, r.CustomerId });
            receipt.HasOne<CashPayment>().WithMany().HasForeignKey(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);
            receipt.Property(r => r.Snapshot)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => JsonSerializer.Deserialize<ReceiptSnapshot>(v, JsonOptions)!,
                    new ValueComparer<ReceiptSnapshot>((a, b) => ReferenceEquals(a, b), v => v.GetHashCode(), v => v));
        });
    }
}
