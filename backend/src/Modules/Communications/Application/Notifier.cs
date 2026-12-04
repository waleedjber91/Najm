using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;

namespace Najm.Modules.Communications.Application;

internal sealed class Notifier(NajmDbContext db, TimeProvider clock) : INotifier, IReminderSchedule
{
    public void Enqueue(NotificationRequest request)
    {
        if (NotificationEvents.Find(request.Event) is null)
        {
            throw new ArgumentException($"Unknown notification event '{request.Event}'.", nameof(request));
        }

        db.Add(Notification.Create(request, clock.GetUtcNow()));
    }

    public async Task<IReadOnlySet<string>> ExistingKeysAsync(IReadOnlyCollection<string> dedupeKeys, CancellationToken ct)
    {
        if (dedupeKeys.Count == 0)
        {
            return new HashSet<string>();
        }

        var found = await db.Set<Notification>().AsNoTracking()
            .Where(n => n.DedupeKey != null && dedupeKeys.Contains(n.DedupeKey))
            .Select(n => n.DedupeKey!)
            .ToListAsync(ct);
        return found.ToHashSet();
    }

    public async Task<IReadOnlyList<int>> ReminderOffsetsAsync(CancellationToken ct) =>
        (await db.Set<NotificationSettings>().AsNoTracking().SingleOrDefaultAsync(s => s.Id == NotificationSettings.SingletonId, ct)
         ?? NotificationSettings.CreateDefault(clock.GetUtcNow())).Offsets;
}
