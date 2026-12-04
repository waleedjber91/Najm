using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Identity.Contracts;

public sealed record StaffAccount(Guid UserId, string MobileNumber);

/// <summary>Lets the Employees module create and enable/disable employee sign-in accounts.</summary>
public interface IStaffAccounts
{
    /// <summary>Creates an Employee user for a Jordanian mobile. Fails if the number is invalid or already used.</summary>
    Task<Result<StaffAccount>> CreateEmployeeAsync(string mobile, CancellationToken ct);

    /// <summary>Disabled users cannot sign in or refresh sessions.</summary>
    Task SetActiveAsync(Guid userId, bool active, CancellationToken ct);
}
