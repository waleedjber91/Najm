using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Promotions.Contracts;

/// <summary>A coupon accepted for an order, with the discount it gives.</summary>
public sealed record CouponQuote(Guid CouponId, string Code, decimal Discount);

/// <summary>
/// Coupon checks and redemption for checkout. <see cref="Redeem"/> and <see cref="ReleaseAsync"/> change the caller's
/// unit of work (shared database context); the caller saves. Call them under the booking lock so usage limits hold.
/// </summary>
public interface ICoupons
{
    /// <param name="isFirstBooking">The customer has no earlier booking that was not cancelled.</param>
    Task<Result<CouponQuote>> QuoteAsync(string code, Guid customerId, decimal subtotal, bool isFirstBooking, CancellationToken ct);

    void Redeem(CouponQuote quote, Guid customerId, Guid orderId);

    /// <summary>Frees the coupon use of an order that was cancelled in full.</summary>
    Task ReleaseAsync(Guid orderId, CancellationToken ct);
}
