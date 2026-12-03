using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Employees.Domain;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Employees.Application;

public sealed record EmployeeInput(string? EmployeeCode, string? FullName, bool IsActive = true);

/// <summary>
/// Result of an admin change plus how many already-reserved jobs it leaves without a valid employee window.
/// Those jobs must be reassigned or flagged (handled with the Bookings module).
/// </summary>
public sealed record WithImpact<T>(T Item, int AffectedReservations);

public sealed partial class EmployeeAdminService(
    NajmDbContext db,
    IStaffAccounts staffAccounts,
    IEmployeeCommitments commitments,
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
        var affected = 0;
        if (employee.IsActive != input.IsActive)
        {
            await staffAccounts.SetActiveAsync(employee.UserId, input.IsActive, ct);
            if (!input.IsActive)
            {
                affected = (await commitments.ActiveReservationsAsync(employee.Id, new TimeRange(now, DateTimeOffset.MaxValue), ct)).Count;
            }
        }

        var (code, name) = fields.Value;
        employee.Update(code, name, input.IsActive, now);
        await db.SaveChangesAsync(ct);
        return new WithImpact<Employee>(employee, affected);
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
