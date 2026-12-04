using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Employees.Contracts;

/// <summary>When an active employee can take jobs: shifts minus unavailability.</summary>
public sealed record EmployeeWorkingTime(Guid EmployeeId, IReadOnlyList<TimeRange> Windows);

/// <summary>Read by Scheduling to compute availability and assign jobs.</summary>
public interface IEmployeeRoster
{
    /// <summary>Active employees with working windows overlapping <paramref name="range"/> (windows are not clipped).</summary>
    Task<IReadOnlyList<EmployeeWorkingTime>> GetWorkingTimeAsync(TimeRange range, CancellationToken ct);
}

/// <summary>What a roster change did to already-booked jobs.</summary>
/// <param name="Affected">Jobs of the employee that no longer fit their working time.</param>
/// <param name="Reassigned">Of those, moved automatically to another employee.</param>
/// <param name="NeedsAttention">Of those, left flagged for an admin (no replacement found).</param>
public sealed record RosterImpact(int Affected, int Reassigned, int NeedsAttention)
{
    public static readonly RosterImpact None = new(0, 0, 0);
}

/// <summary>
/// Implemented by Bookings so Employees can trigger re-planning without depending on it. Called inside the
/// roster change's transaction, after the change is saved.
/// </summary>
public interface IRosterChangeHandler
{
    /// <summary>Re-plans the employee's booked jobs in <paramref name="range"/> that no longer fit their working time.</summary>
    Task<RosterImpact> EmployeeRosterChangedAsync(Guid employeeId, TimeRange range, string reason, CancellationToken ct);
}

public sealed record EmployeeInfo(Guid Id, string EmployeeCode, string FullName, string MobileNumber, bool IsActive, Guid UserId);

/// <summary>Employee names and codes for other modules (booking lists).</summary>
public interface IEmployeeDirectory
{
    Task<IReadOnlyDictionary<Guid, EmployeeInfo>> GetAsync(IReadOnlyCollection<Guid> employeeIds, CancellationToken ct);

    Task<EmployeeInfo?> FindByUserAsync(Guid userId, CancellationToken ct);
}
