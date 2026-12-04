using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Promotions.Contracts;
using Najm.Modules.Promotions.Domain;
using Npgsql;

namespace Najm.Modules.Promotions.Application;

public sealed record CouponWithUsage(Coupon Coupon, int Redemptions);

/// <summary>Coupon administration and the checkout checks behind <see cref="ICoupons"/>.</summary>
public sealed class CouponService(NajmDbContext db, TimeProvider clock) : ICoupons
{
    public async Task<Result<CouponQuote>> QuoteAsync(string code, Guid customerId, decimal subtotal, bool isFirstBooking, CancellationToken ct)
    {
        var normalized = Coupon.NormalizeCode(code);
        var coupon = normalized is null ? null : await db.Set<Coupon>().AsNoTracking().SingleOrDefaultAsync(c => c.Code == normalized, ct);
        if (coupon is not { IsActive: true })
        {
            return PromotionErrors.CouponInvalid;
        }

        var now = clock.GetUtcNow();
        if (now < coupon.ValidFrom || now >= coupon.ValidTo)
        {
            return PromotionErrors.CouponExpired;
        }

        if (coupon.FirstBookingOnly && !isFirstBooking)
        {
            return PromotionErrors.FirstBookingOnly;
        }

        if (coupon.MinSubtotal is { } min && subtotal < min)
        {
            return PromotionErrors.MinSubtotal(min);
        }

        var active = db.Set<CouponRedemption>().Where(r => r.CouponId == coupon.Id && r.ReleasedAt == null);
        if (coupon.MaxRedemptions is { } max && await active.CountAsync(ct) >= max)
        {
            return PromotionErrors.CouponUsedUp;
        }

        if (coupon.MaxPerCustomer is { } perCustomer && await active.CountAsync(r => r.CustomerId == customerId, ct) >= perCustomer)
        {
            return PromotionErrors.CouponAlreadyUsed;
        }

        return new CouponQuote(coupon.Id, coupon.Code, coupon.DiscountFor(subtotal));
    }

    public void Redeem(CouponQuote quote, Guid customerId, Guid orderId) =>
        db.Add(CouponRedemption.Create(quote.CouponId, quote.Code, customerId, orderId, quote.Discount, clock.GetUtcNow()));

    public async Task ReleaseAsync(Guid orderId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        foreach (var redemption in await db.Set<CouponRedemption>().Where(r => r.OrderId == orderId && r.ReleasedAt == null).ToListAsync(ct))
        {
            redemption.Release(now);
        }
    }

    // ---- admin ----

    public async Task<IReadOnlyList<CouponWithUsage>> ListAsync(string? search, CancellationToken ct)
    {
        var query = db.Set<Coupon>().AsNoTracking();
        if (Coupon.NormalizeCode(search) is { } code)
        {
            query = query.Where(c => c.Code.Contains(code));
        }

        var coupons = await query.OrderByDescending(c => c.CreatedAt).Take(500).ToListAsync(ct);
        var ids = coupons.Select(c => c.Id).ToList();
        var usage = await db.Set<CouponRedemption>().AsNoTracking()
            .Where(r => ids.Contains(r.CouponId) && r.ReleasedAt == null)
            .GroupBy(r => r.CouponId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return coupons.Select(c => new CouponWithUsage(c, usage.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<Result<CouponWithUsage>> CreateAsync(string? code, CouponValues values, CancellationToken ct)
    {
        var normalized = Coupon.NormalizeCode(code);
        if (normalized is null)
        {
            return PromotionErrors.CodeInvalid;
        }

        if (!Coupon.IsValid(values))
        {
            return PromotionErrors.ValuesInvalid;
        }

        if (await db.Set<Coupon>().AnyAsync(c => c.Code == normalized, ct))
        {
            return PromotionErrors.CodeTaken;
        }

        var coupon = Coupon.Create(normalized, Clean(values), clock.GetUtcNow());
        db.Add(coupon);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return PromotionErrors.CodeTaken;
        }

        return new CouponWithUsage(coupon, 0);
    }

    public async Task<Result<CouponWithUsage>> UpdateAsync(Guid id, CouponValues values, CancellationToken ct)
    {
        if (!Coupon.IsValid(values))
        {
            return PromotionErrors.ValuesInvalid;
        }

        var coupon = await db.Set<Coupon>().SingleOrDefaultAsync(c => c.Id == id, ct);
        if (coupon is null)
        {
            return PromotionErrors.NotFound;
        }

        coupon.Update(Clean(values), clock.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PromotionErrors.ConcurrentChange;
        }

        var used = await db.Set<CouponRedemption>().CountAsync(r => r.CouponId == id && r.ReleasedAt == null, ct);
        return new CouponWithUsage(coupon, used);
    }

    private static CouponValues Clean(CouponValues v)
    {
        var en = TextNormalization.TrimToNull(v.Description?.En);
        var ar = TextNormalization.TrimToNull(v.Description?.Ar);
        return v with
        {
            Description = en is null && ar is null ? null : new LocalizedText(en ?? ar!, ar ?? en!),
            // PostgreSQL timestamptz columns take UTC values only.
            ValidFrom = v.ValidFrom?.ToUniversalTime(),
            ValidTo = v.ValidTo?.ToUniversalTime(),
        };
    }
}
