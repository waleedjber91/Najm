using System.Globalization;
using System.Security.Cryptography;
using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Payments.Domain;

public enum PaymentMethod
{
    Cash,
}

public enum PaymentRecordStatus
{
    Confirmed,

    /// <summary>Cancelled by an admin (with a reason); the booking is unpaid again.</summary>
    Voided,
}

public enum RecordedBy
{
    Employee,
    Admin,
}

/// <summary>
/// Cash collected at the visit. Immutable once recorded: corrections are made by an admin voiding it (an auditable
/// <see cref="PaymentAdjustment"/>) and recording it again.
/// </summary>
public sealed class CashPayment
{
    private CashPayment() { }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public string BookingReference { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    /// <summary>The employee who collected the cash (the booking's assigned employee).</summary>
    public Guid EmployeeId { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = null!;

    public PaymentMethod Method { get; private set; }

    public PaymentRecordStatus Status { get; private set; }

    public DateTimeOffset CollectedAt { get; private set; }

    public Guid RecordedByUserId { get; private set; }

    public RecordedBy RecordedBy { get; private set; }

    /// <summary>Why an admin recorded it on the employee's behalf.</summary>
    public string? Note { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public string ReceiptNumber { get; private set; } = null!;

    public DateTimeOffset? VoidedAt { get; private set; }

    public Guid? VoidedByUserId { get; private set; }

    public string? VoidReason { get; private set; }

    public uint Version { get; private set; }

    public static CashPayment Record(
        Guid bookingId,
        string bookingReference,
        Guid customerId,
        Guid employeeId,
        decimal amount,
        string currency,
        Guid recordedByUserId,
        RecordedBy recordedBy,
        string? note,
        string? idempotencyKey,
        DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            BookingId = bookingId,
            BookingReference = bookingReference,
            CustomerId = customerId,
            EmployeeId = employeeId,
            Amount = amount,
            Currency = currency,
            Method = PaymentMethod.Cash,
            Status = PaymentRecordStatus.Confirmed,
            CollectedAt = now,
            RecordedByUserId = recordedByUserId,
            RecordedBy = recordedBy,
            Note = note,
            IdempotencyKey = idempotencyKey,
            ReceiptNumber = ReceiptNumbers.New(now),
        };

    public PaymentAdjustment Void(Guid adminUserId, string reason, DateTimeOffset now)
    {
        Status = PaymentRecordStatus.Voided;
        VoidedAt = now;
        VoidedByUserId = adminUserId;
        VoidReason = reason;
        return PaymentAdjustment.Create(Id, AdjustmentKind.Void, -Amount, reason, adminUserId, now);
    }
}

public enum AdjustmentKind
{
    Void,
}

/// <summary>Audit record of an admin correction to a payment.</summary>
public sealed class PaymentAdjustment
{
    private PaymentAdjustment() { }

    public Guid Id { get; private set; }

    public Guid PaymentId { get; private set; }

    public AdjustmentKind Kind { get; private set; }

    public decimal Amount { get; private set; }

    public string Reason { get; private set; } = null!;

    public Guid ActorUserId { get; private set; }

    public DateTimeOffset At { get; private set; }

    public static PaymentAdjustment Create(Guid paymentId, AdjustmentKind kind, decimal amount, string reason, Guid actor, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        PaymentId = paymentId,
        Kind = kind,
        Amount = amount,
        Reason = reason,
        ActorUserId = actor,
        At = now,
    };
}

public sealed record ReceiptLine(LocalizedText Name, decimal Price);

/// <summary>What the customer's receipt shows, frozen when the payment was recorded.</summary>
public sealed record ReceiptSnapshot(
    string ReceiptNumber,
    string BookingReference,
    decimal Amount,
    string Currency,
    PaymentMethod Method,
    DateTimeOffset PaidAt,
    IReadOnlyList<ReceiptLine> Lines,
    string? EmployeeName);

/// <summary>The customer's digital cash receipt (immutable snapshot; flagged if the payment is voided).</summary>
public sealed class PaymentReceipt
{
    private PaymentReceipt() { }

    public Guid Id { get; private set; }

    public Guid PaymentId { get; private set; }

    public Guid BookingId { get; private set; }

    public Guid CustomerId { get; private set; }

    public string ReceiptNumber { get; private set; } = null!;

    public ReceiptSnapshot Snapshot { get; private set; } = null!;

    public DateTimeOffset IssuedAt { get; private set; }

    public DateTimeOffset? VoidedAt { get; private set; }

    public static PaymentReceipt Issue(CashPayment payment, ReceiptSnapshot snapshot) => new()
    {
        Id = Guid.CreateVersion7(payment.CollectedAt),
        PaymentId = payment.Id,
        BookingId = payment.BookingId,
        CustomerId = payment.CustomerId,
        ReceiptNumber = payment.ReceiptNumber,
        Snapshot = snapshot,
        IssuedAt = payment.CollectedAt,
    };

    public void MarkVoided(DateTimeOffset now) => VoidedAt = now;
}

public static class ReceiptNumbers
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>e.g. "R261205-K7M2Q": date of issue plus a random part.</summary>
    public static string New(DateTimeOffset now)
    {
        Span<char> random = stackalloc char[5];
        for (var i = 0; i < random.Length; i++)
        {
            random[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return string.Create(CultureInfo.InvariantCulture, $"R{now.UtcDateTime:yyMMdd}-{new string(random)}");
    }
}
