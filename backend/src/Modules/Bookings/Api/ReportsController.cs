using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Bookings.Application;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Employees.Contracts;

namespace Najm.Modules.Bookings.Api;

/// <summary>Operations reports and booking exports. Dates are business (Amman) dates; ranges are at most 93 days.</summary>
[Route("api/v1/admin")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Reports")]
public sealed class AdminReportsController(
    BookingQueries queries, BookingMapper mapper, IEmployeeDirectory employees, BusinessTime time, TimeProvider clock)
    : ApiControllerBase
{
    /// <summary>Most bookings one export may contain.</summary>
    public const int ExportLimit = 20_000;

    private static string L(LocalizedText text) => text.Get(CultureInfo.CurrentUICulture);

    /// <summary>
    /// Bookings by status, revenue (completed bookings), discounts, cash marked paid and ratings: in total, per day,
    /// per employee, per service area and per package. Bookings count on the day they are scheduled.
    /// </summary>
    [HttpGet("reports/operations")]
    [ProducesResponseType<OperationsReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Operations(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var range = DateRange.Create(from, to, time.LocalDate(clock.GetUtcNow()));
        if (!range.IsSuccess)
        {
            return Failure(range.Error);
        }

        return Ok(await BuildAsync(range.Value, ct));
    }

    /// <summary>The operations report as CSV: one row per day, then per employee, area and package.</summary>
    [HttpGet("reports/operations/export")]
    [Produces("text/csv")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportOperations(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var range = DateRange.Create(from, to, time.LocalDate(clock.GetUtcNow()));
        if (!range.IsSuccess)
        {
            return Failure(range.Error);
        }

        var report = await BuildAsync(range.Value, ct);
        var sections = new (string Section, IEnumerable<ReportLine> Lines)[]
        {
            ("Total", [report.Totals]), ("Day", report.ByDay), ("Employee", report.ByEmployee), ("Area", report.ByArea),
            ("Package", report.ByPackage),
        };
        return Csv.File(
            $"operations-{range.Value.From:yyyy-MM-dd}-{range.Value.To:yyyy-MM-dd}.csv",
            ["Group", "Name", "Bookings", "Completed", "Cancelled", "Customer unavailable", "Open", "Completion %", "Revenue",
             "Discounts", "Collected", "Average ticket", "Ratings", "Average rating"],
            sections.SelectMany(s => s.Lines.Select(l => (IReadOnlyList<object?>)
            [
                s.Section, l.Name, l.Bookings, l.Completed, l.Cancelled, l.CustomerUnavailable, l.Open, l.CompletionRate, l.Revenue,
                l.Discounts, l.Collected, l.AverageTicket, l.Ratings, l.AverageRating,
            ])));
    }

    /// <summary>
    /// Bookings matching the same filters as the bookings list, as CSV (business time). <c>from</c> and <c>to</c> are
    /// required here (at most 93 days).
    /// </summary>
    [HttpGet("bookings/export")]
    [Produces("text/csv")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportBookings(
        DateOnly? from,
        DateOnly? to,
        BookingStatus? status,
        Guid? employeeId,
        Guid? customerId,
        bool? needsAttention,
        string? search,
        CancellationToken ct)
    {
        var range = DateRange.Create(from, to, time.LocalDate(clock.GetUtcNow()));
        if (!range.IsSuccess)
        {
            return Failure(range.Error);
        }

        var bookings = await queries.ExportAsync(
            new AdminBookingFilter(range.Value.From, range.Value.To, status, employeeId, customerId, needsAttention, search, 1, ExportLimit),
            ExportLimit,
            ct);
        var items = await mapper.ToListItemsAsync(bookings, ct);
        var ratings = await queries.RatingsAsync(bookings.Select(b => b.Id).ToList(), ct);
        return Csv.File(
            $"bookings-{range.Value.From:yyyy-MM-dd}-{range.Value.To:yyyy-MM-dd}.csv",
            ["Reference", "Date", "Start", "End", "Status", "Payment", "Customer", "Customer mobile", "Plate", "Vehicle", "Area",
             "Package", "Extras", "Subtotal", "Discount", "Coupon", "Total", "Employee code", "Employee", "Needs attention",
             "Attention reason", "Rating", "Cancellation reason"],
            bookings.Zip(items).Select(pair =>
            {
                var (b, i) = pair;
                return (IReadOnlyList<object?>)
                [
                    b.Reference, DateOnly.FromDateTime(i.StartsAt.DateTime), i.StartsAt.ToString("HH:mm", CultureInfo.InvariantCulture),
                    i.EndsAt.ToString("HH:mm", CultureInfo.InvariantCulture), b.Status.ToString(), b.PaymentStatus.ToString(),
                    i.Customer.Name, i.Customer.Mobile, b.PlateNumber, i.Vehicle, i.ServiceArea, i.Package,
                    string.Join(" + ", b.Lines.Where(l => l.Kind == BookingLineKind.Extra).Select(l => L(l.Name))),
                    b.Subtotal, b.DiscountAmount, b.CouponCode, b.TotalPrice, i.Employee?.Code, i.Employee?.Name, b.NeedsAttention,
                    b.AttentionReason, ratings.TryGetValue(b.Id, out var r) ? r.Score : null, b.CancellationReason,
                ];
            }));
    }

    private async Task<OperationsReport> BuildAsync(DateRange range, CancellationToken ct)
    {
        var bookings = await queries.InRangeAsync(range.From, range.To, ct);
        var ratings = await queries.RatingsAsync(bookings.Select(b => b.Id).ToList(), ct);
        var names = await employees.GetAsync(bookings.Select(b => b.EmployeeId).Distinct().ToList(), ct);
        return OperationsReportBuilder.Build(
            range,
            bookings,
            ratings,
            b => time.LocalDate(b.StartsAt),
            id => names.TryGetValue(id, out var e) ? $"{e.FullName} ({e.EmployeeCode})" : id.ToString(),
            L);
    }
}
