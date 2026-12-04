using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Contracts;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Payments.Domain;
using Npgsql;

namespace Najm.Modules.Payments.Application;

public sealed record PaymentsOptions(string Currency);

/// <param name="Replayed">The idempotency key matched an earlier request; nothing new was recorded.</param>
public sealed record RecordedPayment(CashPayment Payment, PaymentReceipt Receipt, bool Replayed);

/// <summary>
/// Cash collection (MVP: cash only). The booking's payment status, the payment and the receipt are written in one
/// transaction; a booking has at most one confirmed payment.
/// </summary>
public sealed class PaymentService(
    NajmDbContext db,
    IBookingPayments bookings,
    IEmployeeDirectory employees,
    PaymentsOptions options,
    INotifier notifier,
    TimeProvider clock)
{
    private const int MaxReasonLength = 300;

    /// <summary>The assigned employee records the cash they collected (full amount due).</summary>
    public async Task<Result<RecordedPayment>> RecordByEmployeeAsync(
        Guid userId, Guid bookingId, decimal amount, string? idempotencyKey, CancellationToken ct)
    {
        var key = idempotencyKey?.Trim();
        if (key is not null && key.Length is 0 or > 100)
        {
            return PaymentErrors.IdempotencyKeyInvalid;
        }

        if (await employees.FindByUserAsync(userId, ct) is not { IsActive: true } employee)
        {
            return PaymentErrors.NotAnEmployee;
        }

        if (key is not null && await FindByKeyAsync(userId, key, ct) is { } earlier && earlier.Payment.BookingId == bookingId)
        {
            return earlier;
        }

        var booking = await bookings.GetAsync(bookingId, ct);
        if (booking is null || booking.EmployeeId != employee.Id)
        {
            return PaymentErrors.BookingNotFound;
        }

        return await RecordAsync(booking, amount, userId, RecordedBy.Employee, null, key, employee.FullName, ct);
    }

    /// <summary>An admin records cash on the employee's behalf (e.g. their phone was off); the reason is kept.</summary>
    public async Task<Result<RecordedPayment>> RecordByAdminAsync(Guid adminUserId, Guid bookingId, decimal amount, string? reason, CancellationToken ct)
    {
        var note = TextNormalization.TrimToNull(reason);
        if (note is null || note.Length > MaxReasonLength)
        {
            return PaymentErrors.ReasonRequired;
        }

        var booking = await bookings.GetAsync(bookingId, ct);
        if (booking is null)
        {
            return PaymentErrors.BookingNotFound;
        }

        var employee = (await employees.GetAsync([booking.EmployeeId], ct)).GetValueOrDefault(booking.EmployeeId);
        return await RecordAsync(booking, amount, adminUserId, RecordedBy.Admin, note, null, employee?.FullName, ct);
    }

    /// <summary>Voids a payment (audited); the booking becomes unpaid and the receipt is marked void.</summary>
    public async Task<Result<CashPayment>> VoidAsync(Guid adminUserId, Guid paymentId, string? reason, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(reason);
        if (cleaned is null || cleaned.Length > MaxReasonLength)
        {
            return PaymentErrors.ReasonRequired;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.Set<CashPayment>().SingleOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null)
        {
            return PaymentErrors.NotFound;
        }

        if (payment.Status == PaymentRecordStatus.Voided)
        {
            return PaymentErrors.AlreadyVoided;
        }

        var now = clock.GetUtcNow();
        db.Add(payment.Void(adminUserId, cleaned, now));
        var receipt = await db.Set<PaymentReceipt>().SingleOrDefaultAsync(r => r.PaymentId == payment.Id, ct);
        receipt?.MarkVoided(now);
        await bookings.SetPaidAsync(payment.BookingId, paid: false, ct);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PaymentErrors.ConcurrentChange;
        }

        return payment;
    }

    private async Task<Result<RecordedPayment>> RecordAsync(
        BookingPaymentInfo booking,
        decimal amount,
        Guid recordedBy,
        RecordedBy role,
        string? note,
        string? idempotencyKey,
        string? employeeName,
        CancellationToken ct)
    {
        if (!booking.CanCollect)
        {
            return PaymentErrors.NotCollectable;
        }

        if (booking.IsPaid)
        {
            return PaymentErrors.AlreadyPaid;
        }

        if (decimal.Round(amount, 3) != booking.AmountDue)
        {
            return PaymentErrors.AmountMismatch(booking.AmountDue, options.Currency);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var payment = CashPayment.Record(
            booking.BookingId, booking.Reference, booking.CustomerId, booking.EmployeeId, booking.AmountDue, options.Currency,
            recordedBy, role, note, idempotencyKey, now);
        var receipt = PaymentReceipt.Issue(
            payment,
            new ReceiptSnapshot(
                payment.ReceiptNumber,
                booking.Reference,
                payment.Amount,
                payment.Currency,
                payment.Method,
                now,
                booking.Lines.Select(l => new ReceiptLine(l.Name, l.Price)).ToList(),
                employeeName));
        db.Add(payment);
        db.Add(receipt);
        await bookings.SetPaidAsync(booking.BookingId, paid: true, ct);
        var amountText = payment.Amount.ToString("0.000", CultureInfo.InvariantCulture);
        notifier.Enqueue(new NotificationRequest(
            booking.CustomerId,
            NotificationAudience.Customer,
            NotificationEvents.PaymentReceived,
            new Dictionary<string, LocalizedText>
            {
                ["reference"] = new(booking.Reference, booking.Reference),
                ["amount"] = new(amountText, amountText),
                ["currency"] = payment.Currency == "JOD" ? new("JOD", "دينار") : new(payment.Currency, payment.Currency),
                ["receipt"] = new(payment.ReceiptNumber, payment.ReceiptNumber),
            },
            booking.BookingId));
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique)
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            // A retry with the same key that raced the first request: return the first one.
            if (unique.ConstraintName == "ux_cash_payments_recorded_by_idempotency_key" && idempotencyKey is not null
                && await FindByKeyAsync(recordedBy, idempotencyKey, ct) is { } earlier)
            {
                return earlier;
            }

            return PaymentErrors.AlreadyPaid;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return PaymentErrors.ConcurrentChange;
        }

        return new RecordedPayment(payment, receipt, Replayed: false);
    }

    private async Task<RecordedPayment?> FindByKeyAsync(Guid userId, string key, CancellationToken ct)
    {
        var payment = await db.Set<CashPayment>().AsNoTracking()
            .SingleOrDefaultAsync(p => p.RecordedByUserId == userId && p.IdempotencyKey == key, ct);
        if (payment is null)
        {
            return null;
        }

        var receipt = await db.Set<PaymentReceipt>().AsNoTracking().SingleAsync(r => r.PaymentId == payment.Id, ct);
        return new RecordedPayment(payment, receipt, Replayed: true);
    }
}
