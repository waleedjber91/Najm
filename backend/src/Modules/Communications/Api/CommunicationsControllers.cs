using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Communications.Application;
using Najm.Modules.Communications.Contracts;
using Najm.Modules.Communications.Domain;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Communications.Api;

public sealed record NotificationResponse(
    Guid Id, string Event, string Title, string Body, Guid? BookingId, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record NotificationPageResponse(IReadOnlyList<NotificationResponse> Items, int Total, int Unread, int Page, int PageSize);

public sealed record DeviceBody([Required] string Token, [Required] string Platform);

public sealed record TemplateResponse(
    string Event,
    NotificationAudience Audience,
    IReadOnlyList<string> Placeholders,
    LocalizedText Title,
    LocalizedText Body,
    bool InApp,
    bool Push,
    bool WhatsApp,
    bool Sms,
    bool IsCustomized,
    LocalizedText DefaultTitle,
    LocalizedText DefaultBody);

public sealed record TemplateBody(LocalizedText? Title, LocalizedText? Body, bool InApp, bool Push, bool WhatsApp, bool Sms);

public sealed record NotificationSettingsResponse(int FirstReminderMinutes, int SecondReminderMinutes, ChannelStatus Channels);

public sealed record NotificationSettingsBody(int FirstReminderMinutes, int SecondReminderMinutes);

public sealed record DeliveryResponse(
    Guid Id,
    Guid NotificationId,
    string Event,
    NotificationAudience Audience,
    string? Title,
    NotificationChannel Channel,
    DeliveryStatus Status,
    int Attempts,
    string? Recipient,
    string? UserMobile,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset NextAttemptAt);

public sealed record DeliveryPageResponse(IReadOnlyList<DeliveryResponse> Items, int Total, int Page, int PageSize);

/// <summary>Contact Us as shown in the apps (texts in the request language).</summary>
public sealed record ContactResponse(
    string? WhatsApp, string? Phone, string? Email, string? Website, string? Address, string? WorkingHours, string? Message);

public sealed record AdminContactResponse(
    string? WhatsApp, string? Phone, string? Email, string? Website,
    LocalizedText? Address, LocalizedText? WorkingHours, LocalizedText? Message, DateTimeOffset UpdatedAt);

public sealed record ContactBody(
    string? WhatsApp, string? Phone, string? Email, string? Website,
    LocalizedText? Address, LocalizedText? WorkingHours, LocalizedText? Message);

/// <summary>In-app notifications and push devices of the signed-in user (customer or employee).</summary>
[Route("api/v1/me")]
[Authorize]
[Tags("Notifications")]
public sealed class MyNotificationsController(InboxService inbox, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Newest first. <c>unread</c> counts all unread notifications.</summary>
    [HttpGet("notifications")]
    public async Task<NotificationPageResponse> List(int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await inbox.ListAsync(currentUser.RequiredUserId, page, pageSize, ct);
        var culture = CultureInfo.CurrentUICulture;
        return new NotificationPageResponse(
            result.Items.Select(n => new NotificationResponse(n.Id, n.Event, n.Title!.Get(culture), n.Body!.Get(culture), n.BookingId, n.CreatedAt, n.ReadAt)).ToList(),
            result.Total, result.Unread, page, pageSize);
    }

    [HttpPost("notifications/{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        var result = await inbox.MarkReadAsync(currentUser.RequiredUserId, id, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    [HttpPost("notifications/read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await inbox.MarkAllReadAsync(currentUser.RequiredUserId, ct);
        return NoContent();
    }

    /// <summary>Registers this phone for push notifications (FCM token; platform <c>ios</c> or <c>android</c>).</summary>
    [HttpPut("devices")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterDevice(DeviceBody body, CancellationToken ct)
    {
        var result = await inbox.RegisterDeviceAsync(currentUser.RequiredUserId, body.Token, body.Platform, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    /// <summary>Stops push to this phone. Call before signing out.</summary>
    [HttpDelete("devices")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveDevice([FromQuery, Required] string token, CancellationToken ct)
    {
        await inbox.RemoveDeviceAsync(currentUser.RequiredUserId, token, ct);
        return NoContent();
    }
}

/// <summary>Contact Us, for everyone (no sign-in needed).</summary>
[Route("api/v1/contact")]
[AllowAnonymous]
[Tags("Contact")]
public sealed class ContactController(CommunicationSettingsService settings) : ApiControllerBase
{
    [HttpGet]
    public async Task<ContactResponse> Get(CancellationToken ct)
    {
        var c = await settings.GetContactAsync(ct);
        var culture = CultureInfo.CurrentUICulture;
        return new ContactResponse(c.WhatsApp, c.Phone, c.Email, c.Website, c.Address?.Get(culture), c.WorkingHours?.Get(culture), c.Message?.Get(culture));
    }
}

[Route("api/v1/admin")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Communications")]
public sealed class AdminCommunicationsController(
    TemplateService templates,
    CommunicationSettingsService settings,
    ChannelStatus channels,
    NajmDbContext db,
    IUserDirectory users) : ApiControllerBase
{
    [HttpGet("notification-templates")]
    public async Task<IEnumerable<TemplateResponse>> Templates(CancellationToken ct) =>
        (await templates.ListAsync(ct)).Select(ToResponse);

    /// <summary>Texts may use only the event's placeholders, e.g. <c>{reference}</c>.</summary>
    [HttpPut("notification-templates/{eventKey}")]
    [ProducesResponseType<TemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTemplate(string eventKey, TemplateBody body, CancellationToken ct)
    {
        var result = await templates.UpdateAsync(eventKey, new TemplateInput(body.Title, body.Body, body.InApp, body.Push, body.WhatsApp, body.Sms), ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    /// <summary>Back to the built-in text and channels.</summary>
    [HttpDelete("notification-templates/{eventKey}")]
    [ProducesResponseType<TemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetTemplate(string eventKey, CancellationToken ct)
    {
        var result = await templates.ResetAsync(eventKey, ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    [HttpGet("notification-settings")]
    public async Task<NotificationSettingsResponse> Settings(CancellationToken ct)
    {
        var s = await settings.GetSettingsAsync(ct);
        return new NotificationSettingsResponse(s.FirstReminderMinutes, s.SecondReminderMinutes, channels);
    }

    [HttpPut("notification-settings")]
    [ProducesResponseType<NotificationSettingsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(NotificationSettingsBody body, CancellationToken ct)
    {
        var result = await settings.UpdateSettingsAsync(body.FirstReminderMinutes, body.SecondReminderMinutes, ct);
        return result.IsSuccess
            ? Ok(new NotificationSettingsResponse(result.Value.FirstReminderMinutes, result.Value.SecondReminderMinutes, channels))
            : Failure(result.Error);
    }

    /// <summary>Delivery log (push, WhatsApp, SMS), newest first.</summary>
    [HttpGet("notifications/deliveries")]
    public async Task<DeliveryPageResponse> Deliveries(
        DeliveryStatus? status, NotificationChannel? channel, Guid? userId, int page = 1, int pageSize = 50, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var query = db.Set<NotificationDelivery>().AsNoTracking();
        if (status is { } s)
        {
            query = query.Where(d => d.Status == s);
        }

        if (channel is { } c)
        {
            query = query.Where(d => d.Channel == c);
        }

        if (userId is { } u)
        {
            query = query.Where(d => d.UserId == u);
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(d => d.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Join(db.Set<Notification>(), d => d.NotificationId, n => n.Id, (d, n) => new { d, n })
            .ToListAsync(ct);
        var mobiles = await users.GetAsync(rows.Select(r => r.d.UserId).Distinct().ToList(), ct);
        var culture = CultureInfo.CurrentUICulture;
        return new DeliveryPageResponse(
            rows.Select(r => new DeliveryResponse(
                r.d.Id, r.n.Id, r.n.Event, r.n.Audience, r.n.Title?.Get(culture), r.d.Channel, r.d.Status, r.d.Attempts,
                r.d.Recipient, mobiles.GetValueOrDefault(r.d.UserId)?.MobileNumber, r.d.LastError, r.d.CreatedAt, r.d.SentAt,
                r.d.NextAttemptAt)).ToList(),
            total, page, pageSize);
    }

    [HttpGet("contact")]
    public async Task<AdminContactResponse> Contact(CancellationToken ct) => ToAdmin(await settings.GetContactAsync(ct));

    [HttpPut("contact")]
    [ProducesResponseType<AdminContactResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateContact(ContactBody body, CancellationToken ct)
    {
        var result = await settings.UpdateContactAsync(
            new ContactInput(body.WhatsApp, body.Phone, body.Email, body.Website, body.Address, body.WorkingHours, body.Message), ct);
        return result.IsSuccess ? Ok(ToAdmin(result.Value)) : Failure(result.Error);
    }

    private static TemplateResponse ToResponse(EffectiveTemplate t) => new(
        t.Definition.Key, t.Definition.Audience, t.Definition.Placeholders, t.Template.Title, t.Template.Body,
        t.Template.InApp, t.Template.Push, t.Template.WhatsApp, t.Template.Sms, t.IsCustomized, t.Definition.Title, t.Definition.Body);

    private static AdminContactResponse ToAdmin(ContactInfo c) =>
        new(c.WhatsApp, c.Phone, c.Email, c.Website, c.Address, c.WorkingHours, c.Message, c.UpdatedAt);
}
