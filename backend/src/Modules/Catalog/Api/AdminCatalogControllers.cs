using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Catalog.Application;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Api;

// ---------- Request / response shapes ----------

public sealed record LookupBody(string? NameEn, string? NameAr, int SortOrder = 0, bool IsActive = true);

/// <summary><c>logoUrl</c> is only used by vehicle makes (null elsewhere).</summary>
public sealed record AdminLookupResponse(Guid Id, string NameEn, string NameAr, int SortOrder, bool IsActive, string? LogoUrl = null);

/// <summary>A logo picture (multipart/form-data).</summary>
public sealed class LogoForm
{
    public IFormFile? File { get; set; }
}

public sealed record VehicleModelBody(Guid MakeId, string? NameEn, string? NameAr, int SortOrder = 0, bool IsActive = true);

public sealed record AdminVehicleModelResponse(Guid Id, Guid MakeId, string NameEn, string NameAr, int SortOrder, bool IsActive);

public sealed record PriceBody(Guid VehicleCategoryId, decimal Price, int DurationMinutes);

public sealed record FeatureBody(string? En, string? Ar);

public sealed record ExtraBody(
    string? NameEn,
    string? NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    IReadOnlyList<PriceBody>? Prices,
    int SortOrder = 0,
    bool IsActive = true);

public sealed record PackageBody(
    Guid CategoryId,
    string? NameEn,
    string? NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    string? ImageUrl,
    IReadOnlyList<FeatureBody>? Features,
    IReadOnlyList<PriceBody>? Prices,
    int SortOrder = 0,
    bool IsActive = true);

public sealed record AdminPriceResponse(Guid VehicleCategoryId, decimal Price, int DurationMinutes);

public sealed record AdminExtraResponse(
    Guid Id, string NameEn, string NameAr, string? DescriptionEn, string? DescriptionAr,
    int SortOrder, bool IsActive, IReadOnlyList<AdminPriceResponse> Prices);

public sealed record AdminPackageResponse(
    Guid Id, Guid CategoryId, string NameEn, string NameAr, string? DescriptionEn, string? DescriptionAr,
    string? ImageUrl, IReadOnlyList<PackageFeature> Features, int SortOrder, bool IsActive,
    IReadOnlyList<AdminPriceResponse> Prices);

// ---------- Simple bilingual lookups ----------

/// <summary>List, create and update a bilingual lookup. Deactivate with <c>isActive: false</c>; nothing is deleted.</summary>
[Authorize(Policy = Policies.Admin)]
public abstract class AdminLookupControllerBase<T>(LookupAdminService<T> service) : ApiControllerBase
    where T : LookupItem, ICreatableLookup<T>
{
    [HttpGet]
    public async Task<IEnumerable<AdminLookupResponse>> List(CancellationToken ct) =>
        (await service.ListAsync(ct)).Select(ToResponse);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        await service.FindAsync(id, ct) is { } item ? Ok(ToResponse(item)) : Failure(CatalogErrors.NotFound);

    [HttpPost]
    [ProducesResponseType<AdminLookupResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(LookupBody body, CancellationToken ct)
    {
        var result = await service.CreateAsync(ToInput(body), ct);
        return result.IsSuccess
            ? Created($"{Request.Path}/{result.Value.Id}", ToResponse(result.Value))
            : Failure(result.Error);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, LookupBody body, CancellationToken ct)
    {
        var result = await service.UpdateAsync(id, ToInput(body), ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    private static LookupInput ToInput(LookupBody body) => new(body.NameEn, body.NameAr, body.SortOrder, body.IsActive);

    internal static AdminLookupResponse ToResponse(T item) =>
        new(item.Id, item.NameEn, item.NameAr, item.SortOrder, item.IsActive, (item as VehicleMake)?.LogoUrl);
}

[Route("api/v1/admin/catalog/categories")]
[Tags("Admin: Catalog")]
public sealed class AdminServiceCategoriesController(LookupAdminService<ServiceCategory> service)
    : AdminLookupControllerBase<ServiceCategory>(service);

[Route("api/v1/admin/vehicle-categories")]
[Tags("Admin: Vehicles")]
public sealed class AdminVehicleCategoriesController(LookupAdminService<VehicleCategory> service)
    : AdminLookupControllerBase<VehicleCategory>(service);

[Route("api/v1/admin/vehicle-makes")]
[Tags("Admin: Vehicles")]
public sealed class AdminVehicleMakesController(LookupAdminService<VehicleMake> service, VehicleMakeLogoService logos)
    : AdminLookupControllerBase<VehicleMake>(service)
{
    /// <summary>Upload or replace the make's logo (PNG, JPEG or WebP, up to 512 KB; a square picture on a clear background works best).</summary>
    [HttpPut("{id:guid}/logo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 2 * 1024 * 1024)]
    [ProducesResponseType<AdminLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetLogo(Guid id, [FromForm] LogoForm form, CancellationToken ct)
    {
        if (form.File is null || form.File.Length == 0)
        {
            return Failure(CatalogErrors.LogoInvalid);
        }

        await using var content = form.File.OpenReadStream();
        var result = await logos.SetAsync(id, content, ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    /// <summary>Remove the make's logo; the apps show a plain car icon instead.</summary>
    [HttpDelete("{id:guid}/logo")]
    [ProducesResponseType<AdminLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveLogo(Guid id, CancellationToken ct)
    {
        var result = await logos.RemoveAsync(id, ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }
}

[Route("api/v1/admin/vehicle-colors")]
[Tags("Admin: Vehicles")]
public sealed class AdminVehicleColorsController(LookupAdminService<VehicleColor> service)
    : AdminLookupControllerBase<VehicleColor>(service);

// ---------- Vehicle models ----------

[Route("api/v1/admin/vehicle-models")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Vehicles")]
public sealed class AdminVehicleModelsController(CatalogAdminService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<AdminVehicleModelResponse>> List(Guid? makeId, CancellationToken ct) =>
        (await service.ListModelsAsync(makeId, ct)).Select(ToResponse);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminVehicleModelResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        await service.FindModelAsync(id, ct) is { } model ? Ok(ToResponse(model)) : Failure(CatalogErrors.NotFound);

    [HttpPost]
    [ProducesResponseType<AdminVehicleModelResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(VehicleModelBody body, CancellationToken ct) =>
        Respond(await service.SaveModelAsync(null, ToInput(body), ct), created: true);

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminVehicleModelResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, VehicleModelBody body, CancellationToken ct) =>
        Respond(await service.SaveModelAsync(id, ToInput(body), ct), created: false);

    private IActionResult Respond(Result<VehicleModel> result, bool created)
    {
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var response = ToResponse(result.Value);
        return created ? Created($"{Request.Path}/{response.Id}", response) : Ok(response);
    }

    private static VehicleModelInput ToInput(VehicleModelBody b) => new(b.MakeId, b.NameEn, b.NameAr, b.SortOrder, b.IsActive);

    private static AdminVehicleModelResponse ToResponse(VehicleModel m) =>
        new(m.Id, m.MakeId, m.NameEn, m.NameAr, m.SortOrder, m.IsActive);
}

// ---------- Packages ----------

/// <summary>Service packages with per-vehicle-category price (JOD) and duration. Prices are replaced as a whole on update.</summary>
[Route("api/v1/admin/catalog/packages")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Catalog")]
public sealed class AdminPackagesController(CatalogAdminService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<AdminPackageResponse>> List(CancellationToken ct) =>
        (await service.ListPackagesAsync(ct)).Select(ToResponse);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminPackageResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        await service.FindPackageAsync(id, ct) is { } package ? Ok(ToResponse(package)) : Failure(CatalogErrors.NotFound);

    [HttpPost]
    [ProducesResponseType<AdminPackageResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(PackageBody body, CancellationToken ct) =>
        Respond(await service.SavePackageAsync(null, ToInput(body), ct), created: true);

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminPackageResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, PackageBody body, CancellationToken ct) =>
        Respond(await service.SavePackageAsync(id, ToInput(body), ct), created: false);

    private IActionResult Respond(Result<ServicePackage> result, bool created)
    {
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var response = ToResponse(result.Value);
        return created ? Created($"{Request.Path}/{response.Id}", response) : Ok(response);
    }

    private static PackageInput ToInput(PackageBody b) => new(
        b.CategoryId,
        new OfferingInput(b.NameEn, b.NameAr, b.DescriptionEn, b.DescriptionAr, b.SortOrder, b.IsActive,
            b.Prices?.Select(p => new PriceInput(p.VehicleCategoryId, p.Price, p.DurationMinutes)).ToList()),
        b.ImageUrl,
        b.Features?.Select(f => new PackageFeature(f.En ?? string.Empty, f.Ar ?? string.Empty)).ToList());

    private static AdminPackageResponse ToResponse(ServicePackage p) => new(
        p.Id, p.CategoryId, p.NameEn, p.NameAr, p.DescriptionEn, p.DescriptionAr, p.ImageUrl, p.Features,
        p.SortOrder, p.IsActive, AdminPrices.From(p));
}

// ---------- Extras ----------

[Route("api/v1/admin/catalog/extras")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Catalog")]
public sealed class AdminExtrasController(CatalogAdminService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<AdminExtraResponse>> List(CancellationToken ct) =>
        (await service.ListExtrasAsync(ct)).Select(ToResponse);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminExtraResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        await service.FindExtraAsync(id, ct) is { } extra ? Ok(ToResponse(extra)) : Failure(CatalogErrors.NotFound);

    [HttpPost]
    [ProducesResponseType<AdminExtraResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(ExtraBody body, CancellationToken ct) =>
        Respond(await service.SaveExtraAsync(null, ToInput(body), ct), created: true);

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminExtraResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, ExtraBody body, CancellationToken ct) =>
        Respond(await service.SaveExtraAsync(id, ToInput(body), ct), created: false);

    private IActionResult Respond(Result<ServiceExtra> result, bool created)
    {
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var response = ToResponse(result.Value);
        return created ? Created($"{Request.Path}/{response.Id}", response) : Ok(response);
    }

    private static OfferingInput ToInput(ExtraBody b) => new(
        b.NameEn, b.NameAr, b.DescriptionEn, b.DescriptionAr, b.SortOrder, b.IsActive,
        b.Prices?.Select(p => new PriceInput(p.VehicleCategoryId, p.Price, p.DurationMinutes)).ToList());

    private static AdminExtraResponse ToResponse(ServiceExtra e) => new(
        e.Id, e.NameEn, e.NameAr, e.DescriptionEn, e.DescriptionAr, e.SortOrder, e.IsActive, AdminPrices.From(e));
}

internal static class AdminPrices
{
    public static List<AdminPriceResponse> From(ServiceOffering offering) =>
        offering.Prices.Select(p => new AdminPriceResponse(p.VehicleCategoryId, p.Price, p.DurationMinutes)).ToList();
}
