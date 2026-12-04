using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Bookings.Contracts;

public sealed record PaymentLine(LocalizedText Name, decimal Price);

/// <param name="CanCollect">The visit is under way or done (Arrived, ServiceStarted or Completed): cash may be recorded.</param>
public sealed record BookingPaymentInfo(
    Guid BookingId,
    string Reference,
    Guid CustomerId,
    Guid EmployeeId,
    decimal AmountDue,
    bool IsPaid,
    bool CanCollect,
    DateTimeOffset StartsAt,
    IReadOnlyList<PaymentLine> Lines);

/// <summary>
/// What the Payments module needs from bookings, so payment providers can evolve without touching booking logic.
/// </summary>
public interface IBookingPayments
{
    Task<BookingPaymentInfo?> GetAsync(Guid bookingId, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, BookingPaymentInfo>> GetManyAsync(IReadOnlyCollection<Guid> bookingIds, CancellationToken ct);

    /// <summary>Marks the booking paid/unpaid in the current unit of work; the caller saves and commits.</summary>
    Task SetPaidAsync(Guid bookingId, bool paid, CancellationToken ct);
}
