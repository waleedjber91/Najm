using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Promotions.Domain;

public enum DiscountType
{
    Percentage,
    FixedAmount,
}

public sealed record CouponValues(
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
    bool IsActive);

/// <summary>A discount code: percentage (optionally capped) or a fixed amount in JOD, with simple eligibility rules.</summary>
public sealed class Coupon
{
    private Coupon() { }

    public Guid Id { get; private set; }

    /// <summary>Upper case, 3–20 of A–Z, 0–9 and "-". Cannot change after creation.</summary>
    public string Code { get; private set; } = null!;

    public LocalizedText? Description { get; private set; }

    public DiscountType DiscountType { get; private set; }

    /// <summary>Percent (1–100) or JOD amount.</summary>
    public decimal Value { get; private set; }

    /// <summary>Cap for percentage coupons.</summary>
    public decimal? MaxDiscount { get; private set; }

    /// <summary>Minimum order subtotal before the discount.</summary>
    public decimal? MinSubtotal { get; private set; }

    public DateTimeOffset? ValidFrom { get; private set; }

    public DateTimeOffset? ValidTo { get; private set; }

    /// <summary>Total uses across all customers; null = unlimited.</summary>
    public int? MaxRedemptions { get; private set; }

    /// <summary>Uses per customer; null = unlimited.</summary>
    public int? MaxPerCustomer { get; private set; }

    public bool FirstBookingOnly { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public uint Version { get; private set; }

    public static Coupon Create(string code, CouponValues values, DateTimeOffset now)
    {
        var coupon = new Coupon { Id = Guid.CreateVersion7(now), Code = code, CreatedAt = now };
        coupon.Update(values, now);
        return coupon;
    }

    public void Update(CouponValues v, DateTimeOffset now)
    {
        Description = v.Description;
        DiscountType = v.DiscountType;
        Value = v.Value;
        MaxDiscount = v.DiscountType == DiscountType.Percentage ? v.MaxDiscount : null;
        MinSubtotal = v.MinSubtotal;
        ValidFrom = v.ValidFrom;
        ValidTo = v.ValidTo;
        MaxRedemptions = v.MaxRedemptions;
        MaxPerCustomer = v.MaxPerCustomer;
        FirstBookingOnly = v.FirstBookingOnly;
        IsActive = v.IsActive;
        UpdatedAt = now;
    }

    /// <summary>The discount on <paramref name="subtotal"/>, rounded to fils (0.001) and never above the subtotal.</summary>
    public decimal DiscountFor(decimal subtotal)
    {
        var discount = DiscountType == DiscountType.Percentage
            ? Math.Round(subtotal * Value / 100m, 3, MidpointRounding.AwayFromZero)
            : Value;
        if (MaxDiscount is { } cap)
        {
            discount = Math.Min(discount, cap);
        }

        return Math.Min(discount, subtotal);
    }

    public static string? NormalizeCode(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        return normalized is { Length: >= 3 and <= 20 } && normalized.All(c => c is (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-')
            ? normalized
            : null;
    }

    public static bool IsValid(CouponValues v) =>
        (v.DiscountType == DiscountType.Percentage ? v.Value is > 0 and <= 100 : v.Value is > 0 and <= 1000)
        && decimal.Round(v.Value, 3) == v.Value
        && v.MaxDiscount is null or > 0
        && v.MinSubtotal is null or >= 0
        && (v.ValidFrom is null || v.ValidTo is null || v.ValidTo > v.ValidFrom)
        && v.MaxRedemptions is null or >= 1
        && v.MaxPerCustomer is null or >= 1
        && (v.Description is null || (v.Description.En.Length <= 200 && v.Description.Ar.Length <= 200));
}

/// <summary>One use of a coupon by one order (checkout). Released if the whole order is cancelled.</summary>
public sealed class CouponRedemption
{
    private CouponRedemption() { }

    public Guid Id { get; private set; }

    public Guid CouponId { get; private set; }

    public string Code { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    /// <summary>The booking group of the checkout.</summary>
    public Guid OrderId { get; private set; }

    public decimal Discount { get; private set; }

    public DateTimeOffset RedeemedAt { get; private set; }

    public DateTimeOffset? ReleasedAt { get; private set; }

    public static CouponRedemption Create(Guid couponId, string code, Guid customerId, Guid orderId, decimal discount, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        CouponId = couponId,
        Code = code,
        CustomerId = customerId,
        OrderId = orderId,
        Discount = discount,
        RedeemedAt = now,
    };

    public void Release(DateTimeOffset now) => ReleasedAt ??= now;
}
