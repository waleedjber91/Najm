using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Promotions.Application;
using Najm.Modules.Promotions.Domain;

namespace Najm.Modules.Promotions.Api;

public sealed record CouponResponse(
    Guid Id,
    string Code,
    LocalizedText? Description,
    DiscountType DiscountType,
    decimal Value,
    decimal? MaxDiscount,
    decimal? MinSubtotal,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    int? MaxRedemptions,
    int? MaxPerCustomer,
    bool FirstBookingOnly,
    bool IsActive,
    int Redemptions,
    DateTimeOffset CreatedAt);

public sealed record CouponBody(
    LocalizedText? Description,
    DiscountType DiscountType,
    decimal Value,
    decimal? MaxDiscount,
    decimal? MinSubtotal,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    int? MaxRedemptions,
    int? MaxPerCustomer,
    bool FirstBookingOnly,
    bool IsActive = true)
{
    public CouponValues ToValues() => new(
        Description, DiscountType, Value, MaxDiscount, MinSubtotal, ValidFrom, ValidTo, MaxRedemptions, MaxPerCustomer, FirstBookingOnly, IsActive);
}

public sealed record CreateCouponBody(string Code, CouponBody Coupon);

/// <summary>Discount codes. Deactivate instead of deleting, so past bookings keep their history.</summary>
[Route("api/v1/admin/coupons")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Promotions")]
public sealed class AdminCouponsController(CouponService coupons) : ApiControllerBase
{
    /// <summary>Newest first. <c>redemptions</c> counts uses that were not released by a cancellation.</summary>
    [HttpGet]
    public async Task<IEnumerable<CouponResponse>> List(string? search, CancellationToken ct) =>
        (await coupons.ListAsync(search, ct)).Select(ToResponse);

    [HttpPost]
    [ProducesResponseType<CouponResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCouponBody body, CancellationToken ct)
    {
        var result = await coupons.CreateAsync(body.Code, body.Coupon.ToValues(), ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, ToResponse(result.Value)) : Failure(result.Error);
    }

    /// <summary>Everything except the code can change.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<CouponResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, CouponBody body, CancellationToken ct)
    {
        var result = await coupons.UpdateAsync(id, body.ToValues(), ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    private static CouponResponse ToResponse(CouponWithUsage x) => new(
        x.Coupon.Id, x.Coupon.Code, x.Coupon.Description, x.Coupon.DiscountType, x.Coupon.Value, x.Coupon.MaxDiscount,
        x.Coupon.MinSubtotal, x.Coupon.ValidFrom, x.Coupon.ValidTo, x.Coupon.MaxRedemptions, x.Coupon.MaxPerCustomer,
        x.Coupon.FirstBookingOnly, x.Coupon.IsActive, x.Redemptions, x.Coupon.CreatedAt);
}
