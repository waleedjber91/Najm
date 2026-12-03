using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Identity.Contracts;
using Najm.Modules.Identity.Domain;

namespace Najm.Modules.Identity.Application;

internal sealed class StaffAccounts(NajmDbContext db, TimeProvider clock) : IStaffAccounts
{
    public static readonly Error MobileInUse = new(
        "identity.mobile_in_use", ErrorType.Conflict,
        new("This mobile number already has an account.", "رقم الهاتف هذا مرتبط بحساب موجود."));

    public async Task<Result<StaffAccount>> CreateEmployeeAsync(string mobile, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(mobile, out var normalized))
        {
            return IdentityErrors.MobileInvalid;
        }

        if (await db.Set<User>().AnyAsync(u => u.MobileNumber == normalized, ct))
        {
            return MobileInUse;
        }

        // Saved by the caller's SaveChanges so the user and employee profile commit together.
        var user = User.Create(normalized, UserRole.Employee, clock.GetUtcNow());
        db.Add(user);
        return new StaffAccount(user.Id, normalized);
    }

    public async Task SetActiveAsync(Guid userId, bool active, CancellationToken ct)
    {
        var user = await db.Set<User>().SingleOrDefaultAsync(u => u.Id == userId, ct);
        user?.SetStatus(active ? UserStatus.Active : UserStatus.Disabled, clock.GetUtcNow());
    }
}
