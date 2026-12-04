using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Communications.Domain;

namespace Najm.Modules.Communications.Application;

public sealed record TemplateInput(LocalizedText? Title, LocalizedText? Body, bool InApp, bool Push, bool WhatsApp, bool Sms);

/// <summary>One event with its effective template; <c>IsCustomized</c> when an admin changed the default.</summary>
public sealed record EffectiveTemplate(NotificationEventDefinition Definition, NotificationTemplate Template, bool IsCustomized);

public sealed class TemplateService(NajmDbContext db, TimeProvider clock)
{
    /// <summary>The template in use for every event (admin version, or the built-in default).</summary>
    public async Task<Dictionary<string, NotificationTemplate>> EffectiveAsync(CancellationToken ct) =>
        (await ListAsync(ct)).ToDictionary(t => t.Definition.Key, t => t.Template);

    public async Task<IReadOnlyList<EffectiveTemplate>> ListAsync(CancellationToken ct)
    {
        var saved = await db.Set<NotificationTemplate>().AsNoTracking().ToDictionaryAsync(t => t.Event, ct);
        return NotificationEvents.All
            .Select(d => saved.TryGetValue(d.Key, out var t) ? new EffectiveTemplate(d, t, true) : new EffectiveTemplate(d, NotificationTemplate.Default(d), false))
            .ToList();
    }

    public async Task<Result<EffectiveTemplate>> UpdateAsync(string eventKey, TemplateInput input, CancellationToken ct)
    {
        var definition = NotificationEvents.Find(eventKey);
        if (definition is null)
        {
            return CommunicationErrors.EventNotFound;
        }

        var title = Clean(input.Title);
        var body = Clean(input.Body);
        if (title is null || body is null
            || title.En.Length > NotificationTemplate.MaxTitleLength || title.Ar.Length > NotificationTemplate.MaxTitleLength
            || body.En.Length > NotificationTemplate.MaxBodyLength || body.Ar.Length > NotificationTemplate.MaxBodyLength
            || new[] { title.En, title.Ar, body.En, body.Ar }.SelectMany(NotificationTemplate.PlaceholdersIn).Any(p => !definition.Placeholders.Contains(p)))
        {
            return CommunicationErrors.TemplateInvalid;
        }

        var now = clock.GetUtcNow();
        var template = await db.Set<NotificationTemplate>().SingleOrDefaultAsync(t => t.Event == eventKey, ct);
        if (template is null)
        {
            template = NotificationTemplate.Create(eventKey, now);
            db.Add(template);
        }

        template.Update(title, body, input.InApp, input.Push, input.WhatsApp, input.Sms, now);
        await db.SaveChangesAsync(ct);
        return new EffectiveTemplate(definition, template, true);
    }

    /// <summary>Back to the built-in default.</summary>
    public async Task<Result<EffectiveTemplate>> ResetAsync(string eventKey, CancellationToken ct)
    {
        var definition = NotificationEvents.Find(eventKey);
        if (definition is null)
        {
            return CommunicationErrors.EventNotFound;
        }

        await db.Set<NotificationTemplate>().Where(t => t.Event == eventKey).ExecuteDeleteAsync(ct);
        return new EffectiveTemplate(definition, NotificationTemplate.Default(definition), false);
    }

    private static LocalizedText? Clean(LocalizedText? text) =>
        text is null || string.IsNullOrWhiteSpace(text.En) || string.IsNullOrWhiteSpace(text.Ar)
            ? null
            : new LocalizedText(text.En.Trim(), text.Ar.Trim());
}
