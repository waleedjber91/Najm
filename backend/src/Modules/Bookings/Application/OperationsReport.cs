using Najm.BuildingBlocks.Domain;
using Najm.Modules.Bookings.Domain;

namespace Najm.Modules.Bookings.Application;

/// <summary>
/// One group of bookings in a report. Revenue and discounts count completed bookings only; <c>Collected</c> is what was
/// marked paid (cash), whatever the status.
/// </summary>
public sealed record ReportLine(
    string Key,
    string Name,
    int Bookings,
    int Completed,
    int Cancelled,
    int CustomerUnavailable,
    int Open,
    decimal Revenue,
    decimal Discounts,
    decimal Collected,
    int Ratings,
    double? AverageRating)
{
    public decimal AverageTicket => Completed == 0 ? 0 : Math.Round(Revenue / Completed, 3);

    public double CompletionRate => Bookings == 0 ? 0 : Math.Round(100.0 * Completed / Bookings, 1);
}

public sealed record OperationsReport(
    DateOnly From,
    DateOnly To,
    ReportLine Totals,
    IReadOnlyList<ReportLine> ByDay,
    IReadOnlyList<ReportLine> ByEmployee,
    IReadOnlyList<ReportLine> ByArea,
    IReadOnlyList<ReportLine> ByPackage);

public static class OperationsReportBuilder
{
    /// <param name="localDate">The booking's business date.</param>
    /// <param name="employeeName">Name for an employee id (unknown ids show the id).</param>
    /// <param name="text">Picks the language of a stored name.</param>
    public static OperationsReport Build(
        DateRange range,
        IReadOnlyList<Booking> bookings,
        IReadOnlyDictionary<Guid, ServiceRating> ratings,
        Func<Booking, DateOnly> localDate,
        Func<Guid, string> employeeName,
        Func<LocalizedText, string> text)
    {
        ReportLine Line(string key, string name, IEnumerable<Booking> group)
        {
            var list = group.ToList();
            var completed = list.Where(b => b.Status == BookingStatus.Completed).ToList();
            var scores = list.Select(b => ratings.GetValueOrDefault(b.Id)).OfType<ServiceRating>().Select(r => r.Score).ToList();
            return new ReportLine(
                key,
                name,
                list.Count,
                completed.Count,
                list.Count(b => b.Status == BookingStatus.Cancelled),
                list.Count(b => b.Status == BookingStatus.CustomerUnavailable),
                list.Count(b => b.Status is not (BookingStatus.Completed or BookingStatus.Cancelled or BookingStatus.CustomerUnavailable)),
                completed.Sum(b => b.TotalPrice),
                completed.Sum(b => b.DiscountAmount),
                list.Where(b => b.PaymentStatus == PaymentStatus.Paid).Sum(b => b.TotalPrice),
                scores.Count,
                scores.Count == 0 ? null : Math.Round(scores.Average(), 2));
        }

        var days = Enumerable.Range(0, range.Days).Select(range.From.AddDays).ToList();
        var byDay = bookings.ToLookup(localDate);
        var package = (Booking b) => b.Lines.FirstOrDefault(l => l.Kind == BookingLineKind.Package);

        return new OperationsReport(
            range.From,
            range.To,
            Line("total", "Total", bookings),
            days.Select(d => Line(d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), byDay[d])).ToList(),
            bookings.GroupBy(b => b.EmployeeId)
                .Select(g => Line(g.Key.ToString(), employeeName(g.Key), g))
                .OrderByDescending(l => l.Bookings).ThenBy(l => l.Name, StringComparer.Ordinal).ToList(),
            bookings.GroupBy(b => b.ServiceAreaId)
                .Select(g => Line(g.Key.ToString(), text(g.First().ServiceAreaName), g))
                .OrderByDescending(l => l.Bookings).ThenBy(l => l.Name, StringComparer.Ordinal).ToList(),
            bookings.GroupBy(b => b.PackageId)
                .Select(g => Line(g.Key.ToString(), package(g.First()) is { } p ? text(p.Name) : "", g))
                .OrderByDescending(l => l.Bookings).ThenBy(l => l.Name, StringComparer.Ordinal).ToList());
    }
}
