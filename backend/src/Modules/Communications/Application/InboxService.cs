using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Communications.Domain;

namespace Najm.Modules.Communications.Application;

public sealed record InboxPage(IReadOnlyList<Notification> Items, int Total, int Unread);

/// <summary>A signed-in user's in-app notifications and push devices.</summary>
public sealed class InboxService(NajmDbContext db, TimeProvider clock)
{
    private static readonly string[] Platforms = ["ios", "android"];

    public async Task<InboxPage> ListAsync(Guid userId, int page, int pageSize, CancellationToken ct)
    {
        var visible = Visible(userId);
        var total = await visible.CountAsync(ct);
        var unread = await visible.CountAsync(n => n.ReadAt == null, ct);
        var items = await visible.OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new InboxPage(items, total, unread);
    }

    public async Task<Result> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct)
    {
        var notification = await Visible(userId).AsTracking().SingleOrDefaultAsync(n => n.Id == notificationId, ct);
        if (notification is null)
        {
            return CommunicationErrors.NotificationNotFound;
        }

        notification.MarkRead(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task MarkAllReadAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await Visible(userId).Where(n => n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
    }

    /// <summary>Registers (or moves to this user) a phone's push token.</summary>
    public async Task<Result> RegisterDeviceAsync(Guid userId, string? token, string? platform, CancellationToken ct)
    {
        token = token?.Trim();
        platform = platform?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(token) || token.Length > 500 || platform is null || !Platforms.Contains(platform))
        {
            return CommunicationErrors.DeviceInvalid;
        }

        var now = clock.GetUtcNow();
        var device = await db.Set<UserDevice>().SingleOrDefaultAsync(d => d.Token == token, ct);
        if (device is null)
        {
            db.Add(UserDevice.Create(userId, token, platform, now));
        }
        else
        {
            device.Refresh(userId, platform, now);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Registered at the same moment by another request: same outcome.
        }

        return Result.Success();
    }

    /// <summary>Stops push to this phone (call on sign-out).</summary>
    public Task RemoveDeviceAsync(Guid userId, string token, CancellationToken ct) =>
        db.Set<UserDevice>().Where(d => d.UserId == userId && d.Token == token).ExecuteDeleteAsync(ct);

    private IQueryable<Notification> Visible(Guid userId) =>
        db.Set<Notification>().AsNoTracking().Where(n => n.UserId == userId && n.ProcessedAt != null && !n.HiddenInApp);
}
