using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Administration.Application;
using Najm.Modules.Administration.Domain;

namespace Najm.Modules.Administration.Api;

public sealed record AuditEventResponse(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid? ActorId,
    string? ActorMobile,
    string Action,
    string EntityType,
    string? EntityId,
    string Method,
    string Path,
    int StatusCode,
    string? Reason,
    string? Details);

public sealed record AuditPageResponse(IReadOnlyList<AuditEventResponse> Items, int Total, int Page, int PageSize);

public sealed record BrandingName(string En, string Ar);

public sealed record BrandingResponse(BrandingName AppName, string PrimaryColor, string? LogoUrl, string DefaultLanguage, DateTimeOffset? UpdatedAt);

public sealed record BrandingBody(BrandingName? AppName, string? PrimaryColor, string? LogoUrl, string? DefaultLanguage);

internal static class AdministrationMapping
{
    public static BrandingResponse ToResponse(this BrandingSettings b) =>
        new(new BrandingName(b.AppNameEn, b.AppNameAr), b.PrimaryColor, b.LogoUrl, b.DefaultLanguage, b.UpdatedAt);
}

/// <summary>Every successful admin change: who made it, when, on what, and the (sanitized) request. Read-only.</summary>
[Route("api/v1/admin/audit-events")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Audit log")]
public sealed class AdminAuditController(AuditQueries queries, BusinessTime time) : ApiControllerBase
{
    /// <param name="from">First local date (inclusive).</param>
    /// <param name="to">Last local date (inclusive).</param>
    /// <param name="entityType">e.g. <c>Coupons</c>, <c>Attendance</c> (see <c>entity-types</c>).</param>
    /// <param name="search">Action, path, reason, actor mobile or record id.</param>
    [HttpGet]
    public async Task<AuditPageResponse> List(
        DateOnly? from,
        DateOnly? to,
        Guid? actorId,
        string? entityType,
        string? entityId,
        string? search,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var result = await queries.SearchAsync(new AuditFilter(from, to, actorId, entityType, entityId, search, page, pageSize), ct);
        return new AuditPageResponse(
            result.Items.Select(e => new AuditEventResponse(
                e.Id, time.ToLocal(e.OccurredAt), e.ActorId, e.ActorMobile, e.Action, e.EntityType, e.EntityId, e.Method, e.Path,
                e.StatusCode, e.Reason, e.Details)).ToList(),
            result.Total,
            result.Page,
            result.PageSize);
    }

    [HttpGet("entity-types")]
    public Task<List<string>> EntityTypes(CancellationToken ct) => queries.EntityTypesAsync(ct);
}

/// <summary>The product's name, colour, logo and default language, used by the admin site and both apps.</summary>
[Route("api/v1")]
[Tags("Branding")]
public sealed class BrandingController(BrandingService branding, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Public: apps read it at start-up (cache it; it rarely changes).</summary>
    [HttpGet("branding")]
    [AllowAnonymous]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
    public async Task<BrandingResponse> Get(CancellationToken ct) => (await branding.GetAsync(ct)).ToResponse();

    [HttpGet("admin/branding")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<BrandingResponse> GetForAdmin(CancellationToken ct) => (await branding.GetAsync(ct)).ToResponse();

    /// <summary>Saves the branding. Colour <c>#RRGGBB</c>; logo an https image URL or null.</summary>
    [HttpPut("admin/branding")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType<BrandingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(BrandingBody body, CancellationToken ct)
    {
        var result = await branding.UpdateAsync(
            new BrandingValues(body.AppName?.En, body.AppName?.Ar, body.PrimaryColor, body.LogoUrl, body.DefaultLanguage),
            currentUser.RequiredUserId,
            ct);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : Failure(result.Error);
    }
}
