using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Employees.Domain;

namespace Najm.Modules.Employees.Application;

/// <summary>A shift with its attendance (null until recorded).</summary>
public sealed record ShiftAttendance(EmployeeShift Shift, Employee Employee, AttendanceRecord? Record);

public sealed record AttendanceInput(
    AttendanceStatus Status, DateTimeOffset? ActualStart, DateTimeOffset? ActualEnd, string? Notes, string? Reason);

/// <summary>Attendance kept by admins per shift: a daily sheet, per-employee history, recording and adjustments.</summary>
public sealed class AttendanceService(NajmDbContext db, BusinessTime time, TimeProvider clock)
{
    /// <summary>Every (not cancelled) shift starting on a business day, with its attendance.</summary>
    public Task<List<ShiftAttendance>> DayAsync(DateOnly date, CancellationToken ct) =>
        RangeAsync(null, date, date, ct);

    public async Task<Result<List<ShiftAttendance>>> EmployeeAsync(Guid employeeId, DateRange range, CancellationToken ct)
    {
        if (!await db.Set<Employee>().AnyAsync(e => e.Id == employeeId, ct))
        {
            return EmployeeErrors.NotFound;
        }

        return await RangeAsync(employeeId, range.From, range.To, ct);
    }

    public async Task<List<ShiftAttendance>> RangeAsync(Guid? employeeId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var start = time.ToUtc(from, TimeOnly.MinValue);
        var end = time.ToUtc(to.AddDays(1), TimeOnly.MinValue);
        var rows = await (
                from shift in db.Set<EmployeeShift>().AsNoTracking()
                join employee in db.Set<Employee>().AsNoTracking() on shift.EmployeeId equals employee.Id
                join record in db.Set<AttendanceRecord>().AsNoTracking() on shift.Id equals record.ShiftId into records
                from record in records.DefaultIfEmpty()
                where shift.CancelledAt == null && shift.StartsAt >= start && shift.StartsAt < end
                      && (employeeId == null || shift.EmployeeId == employeeId)
                orderby shift.StartsAt, employee.FullName
                select new { shift, employee, record })
            .ToListAsync(ct);
        return rows.Select(r => new ShiftAttendance(r.shift, r.employee, r.record)).ToList();
    }

    /// <summary>Records attendance for a shift, or adjusts it (a reason is then required).</summary>
    public async Task<Result<ShiftAttendance>> RecordAsync(Guid employeeId, Guid shiftId, AttendanceInput input, Guid actor, CancellationToken ct)
    {
        var shift = await db.Set<EmployeeShift>().AsNoTracking().SingleOrDefaultAsync(s => s.Id == shiftId && s.EmployeeId == employeeId, ct);
        if (shift is null)
        {
            return EmployeeErrors.ShiftNotFound;
        }

        if (shift.CancelledAt is not null)
        {
            return EmployeeErrors.ShiftCancelled;
        }

        var now = clock.GetUtcNow();
        var values = new AttendanceValues(
            input.Status, input.ActualStart?.ToUniversalTime(), input.ActualEnd?.ToUniversalTime(), TextNormalization.TrimToNull(input.Notes));
        switch (AttendanceRecord.Problem(shift, values, now))
        {
            case "not_started":
                return EmployeeErrors.AttendanceNotStarted;
            case not null:
                return EmployeeErrors.AttendanceInvalid;
        }

        var record = await db.Set<AttendanceRecord>().SingleOrDefaultAsync(r => r.ShiftId == shiftId, ct);
        if (record is null)
        {
            record = AttendanceRecord.Create(shift, values, actor, now);
            db.Add(record);
        }
        else
        {
            var reason = TextNormalization.TrimToNull(input.Reason);
            if (reason is null || reason.Length > AttendanceRecord.MaxReason)
            {
                return EmployeeErrors.AdjustmentReasonRequired;
            }

            record.Adjust(values, reason, actor, now);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two admins recording the same shift at once (unique shift) or editing the same record (row version).
            return EmployeeErrors.ConcurrentChange;
        }

        var employee = await db.Set<Employee>().AsNoTracking().SingleAsync(e => e.Id == employeeId, ct);
        return new ShiftAttendance(shift, employee, record);
    }
}
