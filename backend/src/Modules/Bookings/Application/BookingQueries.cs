using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Bookings.Application;

public enum BookingScope
{
    Upcoming,
    Past,
}

public sealed record AdminBookingFilter(
    DateOnly? From,
    DateOnly? To,
    BookingStatus? Status,
    Guid? EmployeeId,
    Guid? CustomerId,
    bool? NeedsAttention,
    string? Search,
    int Page,
    int PageSize);

public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int PageNumber, int PageSize);

public sealed record BookingSummary(DateOnly Date, int Total, IReadOnlyDictionary<BookingStatus, int> ByStatus, int NeedsAttention);

public sealed class BookingQueries(NajmDbContext db, IUserDirectory users, BusinessTime time, TimeProvider clock)
{
    public async Task<List<Booking>> ListForCustomerAsync(Guid customerId, BookingScope scope, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var query = db.Set<Booking>().AsNoTracking().Where(b => b.CustomerId == customerId);
        return scope == BookingScope.Upcoming
            ? await query
                .Where(b => (b.EndsAt > now || b.Status == BookingStatus.OnTheWay || b.Status == BookingStatus.Arrived || b.Status == BookingStatus.ServiceStarted)
                            && b.Status != BookingStatus.Cancelled && b.Status != BookingStatus.Completed && b.Status != BookingStatus.CustomerUnavailable)
                .OrderBy(b => b.StartsAt).Take(100).ToListAsync(ct)
            : await query
                .Where(b => (b.EndsAt <= now && b.Status != BookingStatus.OnTheWay && b.Status != BookingStatus.Arrived && b.Status != BookingStatus.ServiceStarted)
                            || b.Status == BookingStatus.Cancelled || b.Status == BookingStatus.Completed || b.Status == BookingStatus.CustomerUnavailable)
                .OrderByDescending(b => b.StartsAt).Take(100).ToListAsync(ct);
    }

    public Task<Booking?> GetAsync(Guid id, Guid? customerId, CancellationToken ct) =>
        db.Set<Booking>().AsNoTracking()
            .Include(b => b.StatusHistory)
            .Include(b => b.AssignmentHistory)
            .AsSplitQuery()
            .SingleOrDefaultAsync(b => b.Id == id && (customerId == null || b.CustomerId == customerId), ct);

    /// <summary>
    /// The employee's jobs for a local date (not cancelled), soonest first. A job still in progress from an earlier day
    /// is included so it can be finished.
    /// </summary>
    public async Task<List<Booking>> ListForEmployeeAsync(Guid employeeId, DateOnly date, CancellationToken ct)
    {
        var start = time.ToUtc(date, TimeOnly.MinValue);
        var end = time.ToUtc(date.AddDays(1), TimeOnly.MinValue);
        return await db.Set<Booking>().AsNoTracking()
            .Where(b => b.EmployeeId == employeeId && b.Status != BookingStatus.Cancelled)
            .Where(b => (b.StartsAt >= start && b.StartsAt < end)
                        || (b.StartsAt < start && (b.Status == BookingStatus.OnTheWay || b.Status == BookingStatus.Arrived || b.Status == BookingStatus.ServiceStarted)))
            .OrderBy(b => b.StartsAt)
            .ToListAsync(ct);
    }

    /// <summary>A job currently or previously assigned to this employee (reassigned jobs disappear from their list).</summary>
    public Task<Booking?> GetForEmployeeAsync(Guid employeeId, Guid bookingId, CancellationToken ct) =>
        db.Set<Booking>().AsNoTracking().SingleOrDefaultAsync(b => b.Id == bookingId && b.EmployeeId == employeeId, ct);

    public Task<List<BookingPhoto>> PhotosAsync(Guid bookingId, CancellationToken ct) =>
        db.Set<BookingPhoto>().AsNoTracking().Where(p => p.BookingId == bookingId).OrderBy(p => p.Kind).ThenBy(p => p.UploadedAt).ToListAsync(ct);

    public async Task<Page<Booking>> SearchAsync(AdminBookingFilter filter, CancellationToken ct)
    {
        var query = await FilterAsync(filter, ct);
        var pageSize = Math.Clamp(filter.PageSize, 1, 200);
        var page = Math.Max(1, filter.Page);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(b => b.StartsAt).ThenBy(b => b.Reference)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new Page<Booking>(items, total, page, pageSize);
    }

    /// <summary>Every booking matching the filter (paging ignored), for exports; at most <paramref name="limit"/>.</summary>
    public async Task<List<Booking>> ExportAsync(AdminBookingFilter filter, int limit, CancellationToken ct) =>
        await (await FilterAsync(filter, ct)).OrderBy(b => b.StartsAt).ThenBy(b => b.Reference).Take(limit).ToListAsync(ct);

    /// <summary>Bookings starting between two local dates (inclusive), for reports.</summary>
    public Task<List<Booking>> InRangeAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var start = time.ToUtc(from, TimeOnly.MinValue);
        var end = time.ToUtc(to.AddDays(1), TimeOnly.MinValue);
        return db.Set<Booking>().AsNoTracking().Where(b => b.StartsAt >= start && b.StartsAt < end).ToListAsync(ct);
    }

    public async Task<Dictionary<Guid, ServiceRating>> RatingsAsync(IReadOnlyCollection<Guid> bookingIds, CancellationToken ct) =>
        await db.Set<ServiceRating>().AsNoTracking().Where(r => bookingIds.Contains(r.BookingId)).ToDictionaryAsync(r => r.BookingId, ct);

    private async Task<IQueryable<Booking>> FilterAsync(AdminBookingFilter filter, CancellationToken ct)
    {
        var query = db.Set<Booking>().AsNoTracking();
        if (filter.From is { } from)
        {
            var start = time.ToUtc(from, TimeOnly.MinValue);
            query = query.Where(b => b.StartsAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = time.ToUtc(to.AddDays(1), TimeOnly.MinValue);
            query = query.Where(b => b.StartsAt < end);
        }

        if (filter.Status is { } status)
        {
            query = query.Where(b => b.Status == status);
        }

        if (filter.EmployeeId is { } employeeId)
        {
            query = query.Where(b => b.EmployeeId == employeeId);
        }

        if (filter.CustomerId is { } customerId)
        {
            query = query.Where(b => b.CustomerId == customerId);
        }

        if (filter.NeedsAttention is { } needsAttention)
        {
            query = query.Where(b => b.NeedsAttention == needsAttention);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var text = filter.Search.Trim();
            var reference = text.ToUpperInvariant();
            var pattern = $"%{text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
            var digits = text.Count(char.IsDigit);
            var customerIds = digits >= 4
                ? (await users.SearchCustomersAsync(text, 200, ct)).Select(u => u.UserId).ToList()
                : [];
            query = query.Where(b =>
                b.Reference == reference
                || EF.Functions.ILike(b.PlateNumber, pattern)
                || customerIds.Contains(b.CustomerId));
        }

        return query;
    }

    /// <summary>Counts for one local date, plus all upcoming bookings flagged for attention.</summary>
    public async Task<BookingSummary> SummaryAsync(DateOnly date, CancellationToken ct)
    {
        var start = time.ToUtc(date, TimeOnly.MinValue);
        var end = time.ToUtc(date.AddDays(1), TimeOnly.MinValue);
        var byStatus = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.StartsAt >= start && b.StartsAt < end)
            .GroupBy(b => b.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);
        var now = clock.GetUtcNow();
        var attention = await db.Set<Booking>().AsNoTracking()
            .CountAsync(b => b.NeedsAttention && b.Status == BookingStatus.Confirmed && b.EndsAt > now, ct);
        return new BookingSummary(date, byStatus.Values.Sum(), byStatus, attention);
    }
}
