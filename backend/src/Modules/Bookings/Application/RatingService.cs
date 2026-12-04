using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Bookings.Domain;

namespace Najm.Modules.Bookings.Application;

public sealed record RatingFilter(DateOnly? From, DateOnly? To, Guid? EmployeeId, int? MaxScore, int Page, int PageSize);

public sealed record RatingSummary(int Count, double? Average, IReadOnlyList<int> Distribution);

public sealed record RatingPage(IReadOnlyList<(ServiceRating Rating, Booking Booking)> Items, int Total, RatingSummary Summary);

/// <summary>Customer ratings after completion (1–5 stars, optional comment), and the admin view of them.</summary>
public sealed class RatingService(NajmDbContext db, Najm.BuildingBlocks.Infrastructure.Time.BusinessTime time, TimeProvider clock)
{
    public async Task<Result<ServiceRating>> RateAsync(Guid customerId, Guid bookingId, int score, string? comment, CancellationToken ct)
    {
        var cleaned = TextNormalization.TrimToNull(comment);
        if (score is < 1 or > 5 || cleaned?.Length > ServiceRating.MaxCommentLength)
        {
            return BookingErrors.RatingInvalid;
        }

        var booking = await db.Set<Booking>().AsNoTracking().SingleOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct);
        if (booking is null)
        {
            return BookingErrors.NotFound;
        }

        var now = clock.GetUtcNow();
        if (booking.Status != BookingStatus.Completed || booking.CompletedAt is not { } completedAt || now - completedAt > ServiceRating.Window)
        {
            return BookingErrors.RatingNotAllowed;
        }

        if (await db.Set<ServiceRating>().AnyAsync(r => r.BookingId == bookingId, ct))
        {
            return BookingErrors.AlreadyRated;
        }

        var rating = ServiceRating.Create(booking, score, cleaned, now);
        db.Add(rating);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return BookingErrors.AlreadyRated;
        }

        return rating;
    }

    public Task<ServiceRating?> GetAsync(Guid bookingId, CancellationToken ct) =>
        db.Set<ServiceRating>().AsNoTracking().SingleOrDefaultAsync(r => r.BookingId == bookingId, ct);

    public async Task<RatingPage> ListAsync(RatingFilter filter, CancellationToken ct)
    {
        var query = db.Set<ServiceRating>().AsNoTracking();
        if (filter.From is { } from)
        {
            var start = time.ToUtc(from, TimeOnly.MinValue);
            query = query.Where(r => r.CreatedAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = time.ToUtc(to.AddDays(1), TimeOnly.MinValue);
            query = query.Where(r => r.CreatedAt < end);
        }

        if (filter.EmployeeId is { } employeeId)
        {
            query = query.Where(r => r.EmployeeId == employeeId);
        }

        // The summary covers the period/employee; the score filter only narrows the list.
        var counts = await query.GroupBy(r => r.Score).Select(g => new { Score = g.Key, Count = g.Count() }).ToListAsync(ct);
        var distribution = Enumerable.Range(1, 5).Select(s => counts.FirstOrDefault(c => c.Score == s)?.Count ?? 0).ToList();
        var count = distribution.Sum();
        var summary = new RatingSummary(
            count,
            count == 0 ? null : Math.Round(distribution.Select((n, i) => n * (i + 1)).Sum() / (double)count, 2),
            distribution);

        if (filter.MaxScore is { } max)
        {
            query = query.Where(r => r.Score <= max);
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Join(db.Set<Booking>(), r => r.BookingId, b => b.Id, (r, b) => new { r, b })
            .ToListAsync(ct);
        return new RatingPage(rows.Select(x => (x.r, x.b)).ToList(), total, summary);
    }
}
