using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Employees.Domain;

namespace Najm.Modules.Employees.Infrastructure;

internal sealed class EmployeeDirectory(NajmDbContext db) : IEmployeeDirectory
{
    public async Task<IReadOnlyDictionary<Guid, EmployeeInfo>> GetAsync(IReadOnlyCollection<Guid> employeeIds, CancellationToken ct)
    {
        if (employeeIds.Count == 0)
        {
            return new Dictionary<Guid, EmployeeInfo>();
        }

        return await db.Set<Employee>().AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, ToInfo, ct);
    }

    public async Task<EmployeeInfo?> FindByUserAsync(Guid userId, CancellationToken ct)
    {
        var employee = await db.Set<Employee>().AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId, ct);
        return employee is null ? null : ToInfo(employee);
    }

    private static EmployeeInfo ToInfo(Employee e) => new(e.Id, e.EmployeeCode, e.FullName, e.MobileNumber, e.IsActive, e.UserId);
}
