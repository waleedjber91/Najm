using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Payments.Application;
using Najm.Modules.Payments.Domain;
using System.Globalization;

namespace Najm.Modules.Payments.Api;

public sealed record CashPaymentBody(decimal Amount);

public sealed record AdminCashPaymentBody(decimal Amount, string? Reason);

public sealed record VoidBody(string? Reason);

public sealed record ReceiptLineResponse(string Name, decimal Price);

/// <param name="Voided">The payment was cancelled by operations after the receipt was issued.</param>
public sealed record ReceiptResponse(
    string ReceiptNumber,
    string BookingReference,
    decimal Amount,
    string Currency,
    PaymentMethod Method,
    DateTimeOffset PaidAt,
    IReadOnlyList<ReceiptLineResponse> Lines,
    string? CollectedBy,
    bool Voided);

public sealed record EmployeeRefResponse(Guid Id, string Code, string Name);

public sealed record CashPaymentResponse(
    Guid Id,
    Guid BookingId,
    string BookingReference,
    decimal Amount,
    string Currency,
    PaymentMethod Method,
    PaymentRecordStatus Status,
    DateTimeOffset CollectedAt,
    RecordedBy RecordedBy,
    string? Note,
    string ReceiptNumber,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    EmployeeRefResponse? Employee,
    string? CustomerName);

public sealed record RecordCashResponse(CashPaymentResponse Payment, ReceiptResponse Receipt);

public sealed record CashTotalsResponse(int ConfirmedCount, decimal ConfirmedAmount, int VoidedCount);

public sealed record CashPageResponse(IReadOnlyList<CashPaymentResponse> Items, int Total, int Page, int PageSize, CashTotalsResponse Totals);

public sealed record EmployeeCashResponse(EmployeeRefResponse? Employee, Guid EmployeeId, int Count, decimal Amount);

public sealed record DailyCashResponse(DateOnly Date, int Count, decimal Amount);

public sealed record CashSummaryResponse(
    DateOnly From, DateOnly To, CashTotalsResponse Totals, IReadOnlyList<EmployeeCashResponse> ByEmployee, IReadOnlyList<DailyCashResponse> ByDate);

public sealed class PaymentMapper(BusinessTime time, IEmployeeDirectory employees, ICustomerAssets customers)
{
    public static ReceiptResponse ToReceipt(PaymentReceipt r)
    {
        var s = r.Snapshot;
        return new ReceiptResponse(
            s.ReceiptNumber,
            s.BookingReference,
            s.Amount,
            s.Currency,
            s.Method,
            s.PaidAt,
            s.Lines.Select(l => new ReceiptLineResponse(l.Name.Get(CultureInfo.CurrentUICulture), l.Price)).ToList(),
            s.EmployeeName,
            r.VoidedAt is not null);
    }

    public ReceiptResponse Localize(ReceiptResponse receipt) => receipt with { PaidAt = time.ToLocal(receipt.PaidAt) };

    public async Task<IReadOnlyList<CashPaymentResponse>> ToResponsesAsync(IReadOnlyList<CashPayment> payments, CancellationToken ct)
    {
        var staff = await employees.GetAsync(payments.Select(p => p.EmployeeId).Distinct().ToList(), ct);
        var profiles = await customers.GetProfilesAsync(payments.Select(p => p.CustomerId).Distinct().ToList(), ct);
        return payments.Select(p => new CashPaymentResponse(
            p.Id,
            p.BookingId,
            p.BookingReference,
            p.Amount,
            p.Currency,
            p.Method,
            p.Status,
            time.ToLocal(p.CollectedAt),
            p.RecordedBy,
            p.Note,
            p.ReceiptNumber,
            p.VoidedAt is { } voided ? time.ToLocal(voided) : null,
            p.VoidReason,
            staff.TryGetValue(p.EmployeeId, out var e) ? new EmployeeRefResponse(e.Id, e.EmployeeCode, e.FullName) : null,
            profiles.TryGetValue(p.CustomerId, out var c) ? c.FullName : null)).ToList();
    }

    public async Task<IReadOnlyList<EmployeeCashResponse>> ToEmployeeTotalsAsync(IReadOnlyList<EmployeeCashTotal> totals, CancellationToken ct)
    {
        var staff = await employees.GetAsync(totals.Select(t => t.EmployeeId).ToList(), ct);
        return totals.Select(t => new EmployeeCashResponse(
            staff.TryGetValue(t.EmployeeId, out var e) ? new EmployeeRefResponse(e.Id, e.EmployeeCode, e.FullName) : null,
            t.EmployeeId,
            t.Count,
            t.Amount)).ToList();
    }

    public async Task<RecordCashResponse> ToRecordResponseAsync(RecordedPayment recorded, CancellationToken ct) =>
        new((await ToResponsesAsync([recorded.Payment], ct))[0], Localize(ToReceipt(recorded.Receipt)));
}

/// <summary>
/// The assigned employee records the cash collected, once they have arrived (before or after completing the service).
/// The amount must be the full amount due. Send an <c>Idempotency-Key</c> header so a retry never records twice.
/// </summary>
[Route("api/v1/employee/bookings/{bookingId:guid}/cash-payment")]
[Authorize(Policy = Policies.Employee)]
[Tags("Employee: Jobs")]
public sealed class EmployeeCashController(PaymentService payments, PaymentMapper mapper, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType<RecordCashResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<RecordCashResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Record(
        Guid bookingId, CashPaymentBody body, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        var result = await payments.RecordByEmployeeAsync(currentUser.RequiredUserId, bookingId, body.Amount, idempotencyKey, ct);
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var response = await mapper.ToRecordResponseAsync(result.Value, ct);
        return result.Value.Replayed ? Ok(response) : StatusCode(StatusCodes.Status201Created, response);
    }
}

/// <summary>The customer's digital cash receipt for a booking.</summary>
[Route("api/v1/me/bookings/{bookingId:guid}/receipt")]
[Authorize(Policy = Policies.Customer)]
[Tags("Bookings")]
public sealed class CustomerReceiptController(PaymentQueries queries, PaymentMapper mapper, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<ReceiptResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid bookingId, CancellationToken ct)
    {
        var receipt = await queries.ReceiptAsync(currentUser.RequiredUserId, bookingId, ct);
        return receipt is null ? Failure(PaymentErrors.ReceiptNotFound) : Ok(mapper.Localize(PaymentMapper.ToReceipt(receipt)));
    }
}

/// <summary>Cash collection records, totals for reconciliation, and audited corrections.</summary>
[Route("api/v1/admin")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Payments")]
public sealed class AdminPaymentsController(
    PaymentService payments, PaymentQueries queries, PaymentMapper mapper, BusinessTime time, ICurrentUser currentUser, TimeProvider clock)
    : ApiControllerBase
{
    /// <param name="from">First local date of collection (inclusive).</param>
    /// <param name="to">Last local date (inclusive).</param>
    [HttpGet("payments/cash")]
    public async Task<CashPageResponse> List(
        DateOnly? from,
        DateOnly? to,
        Guid? employeeId,
        PaymentRecordStatus? status,
        Guid? bookingId,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var result = await queries.ListAsync(new CashPaymentFilter(from, to, employeeId, status, bookingId, page, pageSize), ct);
        return new CashPageResponse(
            await mapper.ToResponsesAsync(result.Items, ct), result.Total, result.Page, result.PageSize, ToTotals(result.Totals));
    }

    /// <summary>Confirmed cash per employee and per day between two local dates (default: today).</summary>
    [HttpGet("payments/cash/summary")]
    public async Task<CashSummaryResponse> Summary(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var today = time.LocalDate(clock.GetUtcNow());
        var summary = await queries.SummaryAsync(from ?? today, to ?? from ?? today, ct);
        return new CashSummaryResponse(
            summary.From,
            summary.To,
            ToTotals(summary.Totals),
            await mapper.ToEmployeeTotalsAsync(summary.ByEmployee, ct),
            summary.ByDate.Select(d => new DailyCashResponse(d.Date, d.Count, d.Amount)).ToList());
    }

    /// <summary>Cash collected between two local dates (at most 93 days), confirmed and voided, as CSV in business time.</summary>
    [HttpGet("payments/cash/export")]
    [Produces("text/csv")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export(DateOnly? from, DateOnly? to, Guid? employeeId, CancellationToken ct)
    {
        var range = DateRange.Create(from, to, time.LocalDate(clock.GetUtcNow()));
        if (!range.IsSuccess)
        {
            return Failure(range.Error);
        }

        var payments = await queries.ExportAsync(range.Value.From, range.Value.To, employeeId, 50_000, ct);
        var rows = await mapper.ToResponsesAsync(payments, ct);
        return Csv.File(
            $"cash-{range.Value.From:yyyy-MM-dd}-{range.Value.To:yyyy-MM-dd}.csv",
            ["Receipt", "Booking", "Collected at", "Amount", "Currency", "Status", "Recorded by", "Employee code", "Employee", "Customer",
             "Note", "Voided at", "Void reason"],
            rows.Select(p => (IReadOnlyList<object?>)
            [
                p.ReceiptNumber, p.BookingReference, p.CollectedAt, p.Amount, p.Currency, p.Status.ToString(), p.RecordedBy.ToString(),
                p.Employee?.Code, p.Employee?.Name, p.CustomerName, p.Note, p.VoidedAt, p.VoidReason,
            ]));
    }
    /// <summary>Voids a payment (reason required, audited). The booking becomes unpaid; cash can then be recorded again.</summary>
    [HttpPost("payments/{id:guid}/void")]
    [ProducesResponseType<CashPaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Void(Guid id, VoidBody body, CancellationToken ct)
    {
        var result = await payments.VoidAsync(currentUser.RequiredUserId, id, body.Reason, ct);
        return result.IsSuccess ? Ok((await mapper.ToResponsesAsync([result.Value], ct))[0]) : Failure(result.Error);
    }

    /// <summary>Records cash on the assigned employee's behalf (e.g. their phone was off). Reason required.</summary>
    [HttpPost("bookings/{bookingId:guid}/cash-payment")]
    [ProducesResponseType<RecordCashResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Record(Guid bookingId, AdminCashPaymentBody body, CancellationToken ct)
    {
        var result = await payments.RecordByAdminAsync(currentUser.RequiredUserId, bookingId, body.Amount, body.Reason, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, await mapper.ToRecordResponseAsync(result.Value, ct))
            : Failure(result.Error);
    }

    private static CashTotalsResponse ToTotals(CashTotals t) => new(t.ConfirmedCount, t.ConfirmedAmount, t.VoidedCount);
}
