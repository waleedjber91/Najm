using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Administration.Domain;

namespace Najm.Modules.Administration.Application;

public sealed record AuditFilter(
    DateOnly? From, DateOnly? To, Guid? ActorId, string? EntityType, string? EntityId, string? Search, int Page, int PageSize);

public sealed record AuditPage(IReadOnlyList<AuditEvent> Items, int Total, int Page, int PageSize);

public sealed class AuditQueries(NajmDbContext db, BusinessTime time)
{
    public async Task<AuditPage> SearchAsync(AuditFilter filter, CancellationToken ct)
    {
        var page = Math.Max(1, filter.Page);
        var size = Math.Clamp(filter.PageSize, 1, 200);
        var query = db.Set<AuditEvent>().AsNoTracking();
        if (filter.From is { } from)
        {
            var start = time.ToUtc(from, TimeOnly.MinValue);
            query = query.Where(e => e.OccurredAt >= start);
        }

        if (filter.To is { } to)
        {
            var end = time.ToUtc(to.AddDays(1), TimeOnly.MinValue);
            query = query.Where(e => e.OccurredAt < end);
        }

        if (filter.ActorId is { } actor)
        {
            query = query.Where(e => e.ActorId == actor);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            query = query.Where(e => e.EntityType == filter.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityId))
        {
            query = query.Where(e => e.EntityId == filter.EntityId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = $"%{filter.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(e =>
                EF.Functions.ILike(e.Action, pattern) || EF.Functions.ILike(e.Path, pattern) ||
                (e.Reason != null && EF.Functions.ILike(e.Reason, pattern)) ||
                (e.ActorMobile != null && EF.Functions.ILike(e.ActorMobile, pattern)) ||
                (e.EntityId != null && EF.Functions.ILike(e.EntityId, pattern)));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(e => e.Sequence)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new AuditPage(items, total, page, size);
    }

    public Task<List<string>> EntityTypesAsync(CancellationToken ct) =>
        db.Set<AuditEvent>().Select(e => e.EntityType).Distinct().OrderBy(t => t).ToListAsync(ct);
}
