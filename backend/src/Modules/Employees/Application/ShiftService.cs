using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Employees.Domain;

namespace Najm.Modules.Employees.Application;

public sealed record ShiftInput(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Notes);

public sealed record UnavailabilityInput(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Reason);

/// <summary>Admin management of individual shifts and unavailability periods.</summary>
public sealed class ShiftService(NajmDbContext db, IEmployeeCommitments commitments, TimeProvider clock)
{
    public async Task<Result<List<EmployeeShift>>> ListShiftsAsync(Guid employeeId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        if (!await db.Set<Employee>().AnyAsync(e => e.Id == employeeId, ct))
        {
            return EmployeeErrors.NotFound;
        }

        return await ShiftsQuery(employeeId, from, to).ToListAsync(ct);
    }

    /// <summary>Shifts for the signed-in employee's own app.</summary>
    public async Task<List<EmployeeShift>> ListOwnShiftsAsync(Guid userId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var employeeId = await db.Set<Employee>().Where(e => e.UserId == userId).Select(e => (Guid?)e.Id).SingleOrDefaultAsync(ct);
        return employeeId is null ? [] : await ShiftsQuery(employeeId.Value, from, to).ToListAsync(ct);
    }

    public async Task<Result<EmployeeShift>> CreateShiftAsync(Guid employeeId, ShiftInput input, CancellationToken ct)
    {
        var employee = await db.Set<Employee>().AsNoTracking().SingleOrDefaultAsync(e => e.Id == employeeId, ct);
        if (employee is null)
        {
            return EmployeeErrors.NotFound;
        }

        if (!employee.IsActive)
        {
            return EmployeeErrors.EmployeeInactive;
        }

        var time = new TimeRange(input.StartsAt.ToUniversalTime(), input.EndsAt.ToUniversalTime());
        if (await ValidateShiftAsync(employeeId, null, time, input.Notes, ct) is { } error)
        {
            return error;
        }

        var shift = EmployeeShift.Create(employeeId, time, Clean(input.Notes), clock.GetUtcNow());
        db.Add(shift);
        await db.SaveChangesAsync(ct);
        return shift;
    }

    public async Task<Result<WithImpact<EmployeeShift>>> UpdateShiftAsync(Guid employeeId, Guid shiftId, ShiftInput input, CancellationToken ct)
    {
        var shift = await ActiveShifts(employeeId).SingleOrDefaultAsync(s => s.Id == shiftId, ct);
        if (shift is null)
        {
            return EmployeeErrors.ShiftNotFound;
        }

        var time = new TimeRange(input.StartsAt.ToUniversalTime(), input.EndsAt.ToUniversalTime());
        if (await ValidateShiftAsync(employeeId, shiftId, time, input.Notes, ct) is { } error)
        {
            return error;
        }

        // Jobs inside the old shift that no longer fit in the new one.
        var reserved = await commitments.ActiveReservationsAsync(employeeId, shift.Time, ct);
        var affected = reserved.Count(r => !time.Contains(r));

        shift.Update(time, Clean(input.Notes), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return new WithImpact<EmployeeShift>(shift, affected);
    }

    public async Task<Result<WithImpact<EmployeeShift>>> CancelShiftAsync(Guid employeeId, Guid shiftId, CancellationToken ct)
    {
        var shift = await ActiveShifts(employeeId).SingleOrDefaultAsync(s => s.Id == shiftId, ct);
        if (shift is null)
        {
            return EmployeeErrors.ShiftNotFound;
        }

        var affected = (await commitments.ActiveReservationsAsync(employeeId, shift.Time, ct)).Count;
        shift.Cancel(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return new WithImpact<EmployeeShift>(shift, affected);
    }

    public async Task<Result<List<EmployeeUnavailability>>> ListUnavailabilityAsync(Guid employeeId, CancellationToken ct)
    {
        if (!await db.Set<Employee>().AnyAsync(e => e.Id == employeeId, ct))
        {
            return EmployeeErrors.NotFound;
        }

        return await db.Set<EmployeeUnavailability>().AsNoTracking()
            .Where(u => u.EmployeeId == employeeId && u.RemovedAt == null)
            .OrderBy(u => u.StartsAt)
            .ToListAsync(ct);
    }

    public async Task<Result<WithImpact<EmployeeUnavailability>>> CreateUnavailabilityAsync(
        Guid employeeId, UnavailabilityInput input, Guid actorUserId, CancellationToken ct)
    {
        if (!await db.Set<Employee>().AnyAsync(e => e.Id == employeeId, ct))
        {
            return EmployeeErrors.NotFound;
        }

        var time = new TimeRange(input.StartsAt.ToUniversalTime(), input.EndsAt.ToUniversalTime());
        var reason = Clean(input.Reason);
        if (time.End <= time.Start || time.Duration > TimeSpan.FromDays(90) || reason is null || reason.Length > 200)
        {
            return EmployeeErrors.UnavailabilityInvalid;
        }

        var affected = (await commitments.ActiveReservationsAsync(employeeId, time, ct)).Count;
        var period = EmployeeUnavailability.Create(employeeId, time, reason, actorUserId, clock.GetUtcNow());
        db.Add(period);
        await db.SaveChangesAsync(ct);
        return new WithImpact<EmployeeUnavailability>(period, affected);
    }

    public async Task<Result> RemoveUnavailabilityAsync(Guid employeeId, Guid id, CancellationToken ct)
    {
        var period = await db.Set<EmployeeUnavailability>()
            .SingleOrDefaultAsync(u => u.Id == id && u.EmployeeId == employeeId && u.RemovedAt == null, ct);
        if (period is null)
        {
            return EmployeeErrors.UnavailabilityNotFound;
        }

        period.Remove(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private IQueryable<EmployeeShift> ActiveShifts(Guid employeeId) =>
        db.Set<EmployeeShift>().Where(s => s.EmployeeId == employeeId && s.CancelledAt == null);

    private IQueryable<EmployeeShift> ShiftsQuery(Guid employeeId, DateTimeOffset? from, DateTimeOffset? to)
    {
        var fromUtc = from?.ToUniversalTime();
        var toUtc = to?.ToUniversalTime();
        return ActiveShifts(employeeId).AsNoTracking()
            .Where(s => fromUtc == null || s.EndsAt > fromUtc)
            .Where(s => toUtc == null || s.StartsAt < toUtc)
            .OrderBy(s => s.StartsAt);
    }

    private async Task<Error?> ValidateShiftAsync(Guid employeeId, Guid? exceptShiftId, TimeRange time, string? notes, CancellationToken ct)
    {
        if (time.End <= time.Start || time.Duration > TimeSpan.FromHours(EmployeeErrors.MaxShiftHours) || notes?.Trim().Length > 500)
        {
            return EmployeeErrors.ShiftInvalid;
        }

        var overlaps = await ActiveShifts(employeeId)
            .AnyAsync(s => s.Id != exceptShiftId && s.StartsAt < time.End && time.Start < s.EndsAt, ct);
        return overlaps ? EmployeeErrors.ShiftOverlap : null;
    }

    private static string? Clean(string? value) => TextNormalization.TrimToNull(value);
}
