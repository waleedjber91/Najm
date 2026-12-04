using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Contracts;
using Najm.Modules.Bookings.Domain;

namespace Najm.Modules.Bookings.Infrastructure;

internal sealed class BookingPayments(NajmDbContext db, TimeProvider clock) : IBookingPayments
{
    public async Task<BookingPaymentInfo?> GetAsync(Guid bookingId, CancellationToken ct) =>
        (await GetManyAsync([bookingId], ct)).GetValueOrDefault(bookingId);

    public async Task<IReadOnlyDictionary<Guid, BookingPaymentInfo>> GetManyAsync(IReadOnlyCollection<Guid> bookingIds, CancellationToken ct)
    {
        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id)).ToListAsync(ct);
        return bookings.ToDictionary(b => b.Id, b => new BookingPaymentInfo(
            b.Id,
            b.Reference,
            b.CustomerId,
            b.EmployeeId,
            b.TotalPrice,
            b.PaymentStatus == PaymentStatus.Paid,
            b.Status is BookingStatus.Arrived or BookingStatus.ServiceStarted or BookingStatus.Completed,
            b.StartsAt,
            Lines(b)));
    }

    /// <summary>The service lines, plus a negative discount line when a coupon was used.</summary>
    private static List<PaymentLine> Lines(Booking b)
    {
        var lines = b.Lines.Select(l => new PaymentLine(l.Name, l.Price)).ToList();
        if (b.DiscountAmount > 0)
        {
            lines.Add(new PaymentLine(new LocalizedText($"Discount ({b.CouponCode})", $"خصم ({b.CouponCode})"), -b.DiscountAmount));
        }

        return lines;
    }

    public async Task SetPaidAsync(Guid bookingId, bool paid, CancellationToken ct)
    {
        var booking = await db.Set<Booking>().SingleAsync(b => b.Id == bookingId, ct);
        booking.SetPaymentStatus(paid ? PaymentStatus.Paid : PaymentStatus.Unpaid, clock.GetUtcNow());
    }
}
