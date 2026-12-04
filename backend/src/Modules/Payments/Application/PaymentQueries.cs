using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Payments.Domain;

namespace Najm.Modules.Payments.Application;

public sealed record CashPaymentFilter(
    DateOnly? From, DateOnly? To, Guid? EmployeeId, PaymentRecordStatus? Status, Guid? BookingId, int Page, int PageSize);

public sealed record CashTotals(int ConfirmedCount, decimal ConfirmedAmount, int VoidedCount);

public sealed record CashPage(IReadOnlyList<CashPayment> Items, int Total, int Page, int PageSize, CashTotals Totals);

public sealed record EmployeeCashTotal(Guid EmployeeId, int Count, decimal Amount);

public sealed record DailyCashTotal(DateOnly Date, int Count, decimal Amount);

public sealed record CashSummary(DateOnly From, DateOnly To, CashTotals Totals, IReadOnlyList<EmployeeCashTotal> ByEmployee, IReadOnlyList<DailyCashTotal> ByDate);

public sealed class PaymentQueries(NajmDbContext db, BusinessTime time)
{
    public async Task<CashPage> ListAsync(CashPaymentFilter filter, CancellationToken ct)
    {
        var query = Filter(filter.From, filter.To, filter.EmployeeId);
        if (filter.BookingId is { } bookingId)
        {
            query = query.Where(p => p.BookingId == bookingId);
        }

        var totals = await TotalsAsync(query, ct);
        if (filter.Status is { } status)
        {
            query = query.Where(p => p.Status == status);
        }

        var pageSize = Math.Clamp(filter.PageSize, 1, 200);
        var page = Math.Max(1, filter.Page);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(p => p.CollectedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new CashPage(items, total, page, pageSize, totals);
    }

    /// <summary>Every payment collected between two local dates (confirmed and voided), oldest first, for exports.</summary>
    public Task<List<CashPayment>> ExportAsync(DateOnly from, DateOnly to, Guid? employeeId, int limit, CancellationToken ct) =>
        Filter(from, to, employeeId).OrderBy(p => p.CollectedAt).Take(limit).ToListAsync(ct);

    /// <summary>Confirmed cash per employee and per local day (for handover and reconciliation).</summary>
    public async Task<CashSummary> SummaryAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var query = Filter(from, to, null);
        var totals = await TotalsAsync(query, ct);
        var confirmed = await query.Where(p => p.Status == PaymentRecordStatus.Confirmed)
            .Select(p => new { p.EmployeeId, p.Amount, p.CollectedAt })
            .ToListAsync(ct);
        var byEmployee = confirmed.GroupBy(p => p.EmployeeId)
            .Select(g => new EmployeeCashTotal(g.Key, g.Count(), g.Sum(p => p.Amount)))
            .OrderByDescending(e => e.Amount)
            .ToList();
        var byDate = confirmed.GroupBy(p => time.LocalDate(p.CollectedAt))
            .Select(g => new DailyCashTotal(g.Key, g.Count(), g.Sum(p => p.Amount)))
            .OrderBy(d => d.Date)
            .ToList();
        return new CashSummary(from, to, totals, byEmployee, byDate);
    }

    /// <summary>The customer's receipt for a booking (latest payment, including a voided one so the app can show it).</summary>
    public Task<PaymentReceipt?> ReceiptAsync(Guid customerId, Guid bookingId, CancellationToken ct) =>
        db.Set<PaymentReceipt>().AsNoTracking()
            .Where(r => r.BookingId == bookingId && r.CustomerId == customerId)
            .OrderByDescending(r => r.IssuedAt)
            .FirstOrDefaultAsync(ct);

    private IQueryable<CashPayment> Filter(DateOnly? from, DateOnly? to, Guid? employeeId)
    {
        var query = db.Set<CashPayment>().AsNoTracking();
        if (from is { } f)
        {
            var start = time.ToUtc(f, TimeOnly.MinValue);
            query = query.Where(p => p.CollectedAt >= start);
        }

        if (to is { } t)
        {
            var end = time.ToUtc(t.AddDays(1), TimeOnly.MinValue);
            query = query.Where(p => p.CollectedAt < end);
        }

        if (employeeId is { } id)
        {
            query = query.Where(p => p.EmployeeId == id);
        }

        return query;
    }

    private static async Task<CashTotals> TotalsAsync(IQueryable<CashPayment> query, CancellationToken ct)
    {
        var groups = await query.GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Amount = g.Sum(p => p.Amount) })
            .ToListAsync(ct);
        var confirmed = groups.FirstOrDefault(g => g.Status == PaymentRecordStatus.Confirmed);
        var voided = groups.FirstOrDefault(g => g.Status == PaymentRecordStatus.Voided);
        return new CashTotals(confirmed?.Count ?? 0, confirmed?.Amount ?? 0, voided?.Count ?? 0);
    }
}
