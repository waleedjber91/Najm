using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Employees.Domain;

namespace Najm.Modules.Employees.Infrastructure;

internal sealed class EmployeeRoster(NajmDbContext db) : IEmployeeRoster
{
    public async Task<IReadOnlyList<EmployeeWorkingTime>> GetWorkingTimeAsync(TimeRange range, CancellationToken ct)
    {
        var activeEmployees = db.Set<Employee>().Where(e => e.IsActive).Select(e => e.Id);

        var shifts = await db.Set<EmployeeShift>().AsNoTracking()
            .Where(s => s.CancelledAt == null && activeEmployees.Contains(s.EmployeeId))
            .Where(s => s.StartsAt < range.End && range.Start < s.EndsAt)
            .Select(s => new { s.EmployeeId, s.StartsAt, s.EndsAt })
            .ToListAsync(ct);

        var employeeIds = shifts.Select(s => s.EmployeeId).Distinct().ToList();
        var unavailable = await db.Set<EmployeeUnavailability>().AsNoTracking()
            .Where(u => u.RemovedAt == null && employeeIds.Contains(u.EmployeeId))
            .Where(u => u.StartsAt < range.End && range.Start < u.EndsAt)
            .Select(u => new { u.EmployeeId, u.StartsAt, u.EndsAt })
            .ToListAsync(ct);

        return shifts
            .GroupBy(s => s.EmployeeId)
            .Select(group => new EmployeeWorkingTime(
                group.Key,
                TimeRange.Subtract(
                    group.Select(s => new TimeRange(s.StartsAt, s.EndsAt)),
                    unavailable.Where(u => u.EmployeeId == group.Key).Select(u => new TimeRange(u.StartsAt, u.EndsAt)).ToList())))
            .Where(w => w.Windows.Count > 0)
            .OrderBy(w => w.EmployeeId)
            .ToList();
    }
}
