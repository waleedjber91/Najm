using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Identity.Contracts;
using Najm.Modules.Identity.Domain;

namespace Najm.Modules.Identity.Application;

internal sealed class UserDirectory(NajmDbContext db) : IUserDirectory
{
    public async Task<IReadOnlyDictionary<Guid, UserSummary>> GetAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, UserSummary>();
        }

        var users = await db.Set<User>().AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        return users.ToDictionary(u => u.Id, ToSummary);
    }

    public async Task<IReadOnlyList<UserSummary>> SearchCustomersAsync(string? mobileDigits, int limit, CancellationToken ct)
    {
        var digits = new string(TextNormalization.ToAsciiDigits(mobileDigits ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        // Stored numbers are +9627XXXXXXXX; a local "07…" search matches after dropping the leading 0.
        if (digits.StartsWith('0'))
        {
            digits = digits[1..];
        }

        var query = db.Set<User>().AsNoTracking().Where(u => u.Role == UserRole.Customer);
        if (digits.Length > 0)
        {
            query = query.Where(u => u.MobileNumber.Contains(digits));
        }

        var users = await query.OrderByDescending(u => u.CreatedAt).Take(limit).ToListAsync(ct);
        return users.Select(ToSummary).ToList();
    }

    private static UserSummary ToSummary(User u) => new(u.Id, u.MobileNumber, u.RoleName, u.Status == UserStatus.Active, u.CreatedAt);
}
