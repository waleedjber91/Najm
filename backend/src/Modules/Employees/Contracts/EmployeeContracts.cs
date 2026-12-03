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

/// <summary>
/// Implemented by Scheduling so Employees can report which reserved jobs an admin change affects
/// (without Employees depending on Scheduling).
/// </summary>
public interface IEmployeeCommitments
{
    /// <summary>Active (not released) job reservations of the employee overlapping <paramref name="range"/>.</summary>
    Task<IReadOnlyList<TimeRange>> ActiveReservationsAsync(Guid employeeId, TimeRange range, CancellationToken ct);
}
