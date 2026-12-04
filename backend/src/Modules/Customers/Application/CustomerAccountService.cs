using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Customers.Application;

/// <summary>Admins can block a customer from signing in (abuse, fraud, a closed account) and later allow them again.</summary>
public sealed class CustomerAccountService(NajmDbContext db, IUserDirectory users, IStaffAccounts accounts)
{
    public const int MaxReason = 300;

    public static readonly Error ReasonRequired = new(
        "customers.reason_required", ErrorType.Validation,
        new("Give a reason (up to 300 characters).", "اذكر السبب (حتى 300 حرف)."));

    /// <param name="reason">Required to deactivate; recorded in the audit log.</param>
    public async Task<Result> SetActiveAsync(Guid customerId, bool active, string? reason, CancellationToken ct)
    {
        var user = (await users.GetAsync([customerId], ct)).GetValueOrDefault(customerId);
        if (user is null || user.Role != "Customer")
        {
            return CustomerErrors.CustomerNotFound;
        }

        reason = TextNormalization.TrimToNull(reason);
        if (!active && (reason is null || reason.Length > MaxReason))
        {
            return ReasonRequired;
        }

        await accounts.SetActiveAsync(customerId, active, ct);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
