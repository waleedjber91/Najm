using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Employees.Application;
using Najm.Modules.Employees.Domain;

namespace Najm.Modules.Employees.Api;

/// <param name="Reason">Required when changing attendance that was already recorded.</param>
public sealed record AttendanceBody(
    AttendanceStatus Status, DateTimeOffset? ActualStart, DateTimeOffset? ActualEnd, string? Notes, string? Reason);

/// <summary>One shift and its attendance; <c>status</c> is null until recorded. Times are in business time.</summary>
public sealed record AttendanceResponse(
    Guid ShiftId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    DateTimeOffset ShiftStartsAt,
    DateTimeOffset ShiftEndsAt,
    AttendanceStatus? Status,
    DateTimeOffset? ActualStart,
    DateTimeOffset? ActualEnd,
    int? LateMinutes,
    string? Notes,
    string? AdjustmentReason,
    int Adjustments,
    DateTimeOffset? UpdatedAt);

public sealed record AttendanceCounts(int Shifts, int Recorded, int Present, int Late, int Absent, int Excused);

public sealed record AttendanceDayResponse(DateOnly Date, AttendanceCounts Counts, IReadOnlyList<AttendanceResponse> Shifts);

public sealed record AttendanceHistoryResponse(DateOnly From, DateOnly To, AttendanceCounts Counts, IReadOnlyList<AttendanceResponse> Shifts);

/// <summary>
/// Attendance per shift, kept by admins: a daily sheet, each employee's history, recording and adjusting
/// (adjustments need a reason), and a CSV export. Only an excused absence can be recorded before a shift starts.
/// </summary>
[Route("api/v1/admin")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Attendance")]
public sealed class AdminAttendanceController(AttendanceService attendance, BusinessTime time, ICurrentUser currentUser, TimeProvider clock)
    : ApiControllerBase
{
    /// <summary>The sheet for a local date (default today): every shift starting that day.</summary>
    [HttpGet("attendance")]
    public async Task<AttendanceDayResponse> Day(DateOnly? date, CancellationToken ct)
    {
        var day = date ?? time.LocalDate(clock.GetUtcNow());
        var rows = (await attendance.DayAsync(day, ct)).Select(ToResponse).ToList();
        return new AttendanceDayResponse(day, Count(rows), rows);
    }

    /// <summary>An employee's shifts and attendance between two local dates (at most 93 days; default today).</summary>
    [HttpGet("employees/{employeeId:guid}/attendance")]
    [ProducesResponseType<AttendanceHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> History(Guid employeeId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var range = DateRange.Create(from, to, time.LocalDate(clock.GetUtcNow()));
        if (!range.IsSuccess)
        {
            return Failure(range.Error);
        }

        var result = await attendance.EmployeeAsync(employeeId, range.Value, ct);
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var rows = result.Value.Select(ToResponse).ToList();
        return Ok(new AttendanceHistoryResponse(range.Value.From, range.Value.To, Count(rows), rows));
    }

    /// <summary>Records attendance for a shift, or changes it (then <c>reason</c> is required).</summary>
    [HttpPut("employees/{employeeId:guid}/attendance/{shiftId:guid}")]
    [ProducesResponseType<AttendanceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Record(Guid employeeId, Guid shiftId, AttendanceBody body, CancellationToken ct)
    {
        var result = await attendance.RecordAsync(
            employeeId,
            shiftId,
            new AttendanceInput(body.Status, body.ActualStart, body.ActualEnd, body.Notes, body.Reason),
            currentUser.RequiredUserId,
            ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    /// <summary>All shifts and attendance between two local dates as a spreadsheet (CSV, business time).</summary>
    [HttpGet("attendance/export")]
    [Produces("text/csv")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var range = DateRange.Create(from, to, time.LocalDate(clock.GetUtcNow()));
        if (!range.IsSuccess)
        {
            return Failure(range.Error);
        }

        var rows = await attendance.RangeAsync(null, range.Value.From, range.Value.To, ct);
        return Csv.File(
            $"attendance-{range.Value.From:yyyy-MM-dd}-{range.Value.To:yyyy-MM-dd}.csv",
            ["Date", "Employee code", "Employee", "Shift start", "Shift end", "Status", "Actual start", "Actual end",
             "Late minutes", "Notes", "Adjustments", "Last adjustment reason"],
            rows.Select(ToResponse).Select(r => (IReadOnlyList<object?>)
            [
                DateOnly.FromDateTime(r.ShiftStartsAt.DateTime), r.EmployeeCode, r.EmployeeName, r.ShiftStartsAt, r.ShiftEndsAt,
                r.Status?.ToString() ?? "Not recorded", r.ActualStart, r.ActualEnd, r.LateMinutes, r.Notes, r.Adjustments,
                r.AdjustmentReason,
            ]));
    }

    private AttendanceResponse ToResponse(ShiftAttendance row)
    {
        var (shift, employee, record) = row;
        var late = record?.ActualStart is { } start && start > shift.StartsAt ? (int?)(int)Math.Round((start - shift.StartsAt).TotalMinutes) : null;
        return new AttendanceResponse(
            shift.Id,
            employee.Id,
            employee.EmployeeCode,
            employee.FullName,
            time.ToLocal(shift.StartsAt),
            time.ToLocal(shift.EndsAt),
            record?.Status,
            record?.ActualStart is { } a ? time.ToLocal(a) : null,
            record?.ActualEnd is { } e ? time.ToLocal(e) : null,
            late is > 0 ? late : null,
            record?.Notes,
            record?.AdjustmentReason,
            record?.Adjustments ?? 0,
            record is null ? null : time.ToLocal(record.UpdatedAt));
    }

    private static AttendanceCounts Count(List<AttendanceResponse> rows) => new(
        rows.Count,
        rows.Count(r => r.Status is not null),
        rows.Count(r => r.Status == AttendanceStatus.Present),
        rows.Count(r => r.Status == AttendanceStatus.Late),
        rows.Count(r => r.Status == AttendanceStatus.Absent),
        rows.Count(r => r.Status == AttendanceStatus.Excused));
}
