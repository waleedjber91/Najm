using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Coverage.Application;
using Najm.Modules.Coverage.Domain;

namespace Najm.Modules.Coverage.Api;

public sealed record CoveredAreaResponse(Guid Id, string Name);

public sealed record CoverageCheckResponse(bool IsCovered, CoveredAreaResponse? ServiceArea);

public sealed record ServiceAreaBody(string? NameEn, string? NameAr, IReadOnlyList<GeoPoint>? Boundary, bool IsActive = true);

public sealed record AdminServiceAreaResponse(
    Guid Id, string NameEn, string NameAr, IReadOnlyList<GeoPoint> Boundary, bool IsActive, DateTimeOffset UpdatedAt);

[Route("api/v1/coverage")]
[AllowAnonymous]
[Tags("Coverage")]
public sealed class CoverageController(CoverageService coverage) : ApiControllerBase
{
    /// <summary>Whether Najm serves this location. Call before showing packages/slots for a pin or address.</summary>
    [HttpGet("check")]
    [ProducesResponseType<CoverageCheckResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Check([BindRequired] double latitude, [BindRequired] double longitude, CancellationToken ct)
    {
        if (!CoverageService.IsValidLocation(latitude, longitude))
        {
            return Failure(CoverageErrors.LocationInvalid);
        }

        var match = await coverage.FindAreaAsync(latitude, longitude, ct);
        return Ok(new CoverageCheckResponse(
            match is not null,
            match is null ? null : new CoveredAreaResponse(match.ServiceAreaId, match.Name.Get(CultureInfo.CurrentUICulture))));
    }
}

/// <summary>Service areas. Boundary is an ordered list of {latitude, longitude} points (3–500, inside Jordan).</summary>
[Route("api/v1/admin/service-areas")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Coverage")]
public sealed class AdminServiceAreasController(CoverageService coverage) : ApiControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<AdminServiceAreaResponse>> List(CancellationToken ct) =>
        (await coverage.ListAsync(ct)).Select(ToResponse);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminServiceAreaResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        await coverage.FindAsync(id, ct) is { } area ? Ok(ToResponse(area)) : Failure(CoverageErrors.NotFound);

    [HttpPost]
    [ProducesResponseType<AdminServiceAreaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(ServiceAreaBody body, CancellationToken ct) =>
        Respond(await coverage.SaveAsync(null, ToInput(body), ct), created: true);

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminServiceAreaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(Guid id, ServiceAreaBody body, CancellationToken ct) =>
        Respond(await coverage.SaveAsync(id, ToInput(body), ct), created: false);

    private IActionResult Respond(Result<ServiceArea> result, bool created)
    {
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var response = ToResponse(result.Value);
        return created ? Created($"{Request.Path}/{response.Id}", response) : Ok(response);
    }

    private static ServiceAreaInput ToInput(ServiceAreaBody b) => new(b.NameEn, b.NameAr, b.Boundary, b.IsActive);

    private static AdminServiceAreaResponse ToResponse(ServiceArea a) =>
        new(a.Id, a.NameEn, a.NameAr, a.Boundary, a.IsActive, a.UpdatedAt);
}
