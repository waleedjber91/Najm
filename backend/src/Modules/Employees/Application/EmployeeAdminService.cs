using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Employees.Domain;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Employees.Application;

public sealed record EmployeeInput(string? EmployeeCode, string? FullName, bool IsActive = true);

/// <summary>Result of an admin roster change plus what happened to the employee's booked jobs it affected.</summary>
public sealed record WithImpact<T>(T Item, RosterImpact Impact);

/// <summary>Reasons recorded on bookings moved or flagged because of a roster change.</summary>
public static class RosterChangeReasons
{
    public const string ShiftChanged = "shift_changed";
    public const string ShiftCancelled = "shift_cancelled";
    public const string Unavailable = "employee_unavailable";
    public const string Deactivated = "employee_deactivated";
}

internal static class RosterChanges
{
    /// <summary>
    /// Saves the roster change and re-plans affected jobs in one transaction, so a failure leaves neither half applied.
    /// </summary>
    public static async Task<RosterImpact> SaveAndReplanAsync(
        NajmDbContext db, IRosterChangeHandler handler, Guid employeeId, TimeRange range, string reason, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        await db.SaveChangesAsync(ct);
        var impact = await handler.EmployeeRosterChangedAsync(employeeId, range, reason, ct);
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        return impact;
    }
}

public sealed partial class EmployeeAdminService(
    NajmDbContext db,
    IStaffAccounts staffAccounts,
    IRosterChangeHandler rosterChanges,
    TimeProvider clock)
{
    public Task<List<Employee>> ListAsync(CancellationToken ct) =>
        db.Set<Employee>().AsNoTracking().OrderBy(e => e.EmployeeCode).ToListAsync(ct);

    public async Task<Result<Employee>> GetAsync(Guid id, CancellationToken ct) =>
        await db.Set<Employee>().AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct) is { } employee
            ? employee
            : EmployeeErrors.NotFound;

    /// <summary>Creates the employee and their sign-in account (WhatsApp OTP via the Employee app) in one transaction.</summary>
    public async Task<Result<Employee>> CreateAsync(string? mobile, EmployeeInput input, CancellationToken ct)
    {
        var fields = await ValidateAsync(null, input, ct);
        if (!fields.IsSuccess)
        {
            return fields.Error;
        }

        var account = await staffAccounts.CreateEmployeeAsync(mobile ?? string.Empty, ct);
        if (!account.IsSuccess)
        {
            return account.Error;
        }

        var (code, name) = fields.Value;
        var employee = Employee.Create(account.Value.UserId, account.Value.MobileNumber, code, name, clock.GetUtcNow());
        db.Add(employee);
        await db.SaveChangesAsync(ct);
        return employee;
    }

    /// <summary>Deactivating also disables sign-in and reports future reserved jobs that need reassignment.</summary>
    public async Task<Result<WithImpact<Employee>>> UpdateAsync(Guid id, EmployeeInput input, CancellationToken ct)
    {
        var employee = await db.Set<Employee>().SingleOrDefaultAsync(e => e.Id == id, ct);
        if (employee is null)
        {
            return EmployeeErrors.NotFound;
        }

        var fields = await ValidateAsync(id, input, ct);
        if (!fields.IsSuccess)
        {
            return fields.Error;
        }

        var now = clock.GetUtcNow();
        var deactivating = employee.IsActive && !input.IsActive;
        if (employee.IsActive != input.IsActive)
        {
            await staffAccounts.SetActiveAsync(employee.UserId, input.IsActive, ct);
        }

        var (code, name) = fields.Value;
        employee.Update(code, name, input.IsActive, now);
        if (!deactivating)
        {
            await db.SaveChangesAsync(ct);
            return new WithImpact<Employee>(employee, RosterImpact.None);
        }

        var impact = await RosterChanges.SaveAndReplanAsync(
            db, rosterChanges, employee.Id, new TimeRange(now, DateTimeOffset.MaxValue), RosterChangeReasons.Deactivated, ct);
        return new WithImpact<Employee>(employee, impact);
    }

    private async Task<Result<(string Code, string Name)>> ValidateAsync(Guid? id, EmployeeInput input, CancellationToken ct)
    {
        var name = input.FullName?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 100)
        {
            return EmployeeErrors.NameInvalid;
        }

        var code = input.EmployeeCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!CodePattern().IsMatch(code))
        {
            return EmployeeErrors.CodeInvalid;
        }

        if (await db.Set<Employee>().AnyAsync(e => e.EmployeeCode == code && e.Id != id, ct))
        {
            return EmployeeErrors.CodeDuplicate;
        }

        return (code, name);
    }

    [GeneratedRegex("^[A-Z0-9-]{1,20}$")]
    private static partial Regex CodePattern();
}
