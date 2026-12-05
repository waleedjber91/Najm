using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Infrastructure.Storage;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Catalog.Application;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Api;

public sealed record LookupResponse(Guid Id, string Name);

public sealed record VehicleModelResponse(Guid Id, Guid MakeId, string Name);

/// <summary><c>logoUrl</c> is a path on this API (null when no logo was uploaded).</summary>
public sealed record VehicleMakeResponse(Guid Id, string Name, string? LogoUrl);

/// <summary>Price in JOD and duration for one vehicle category.</summary>
public sealed record PriceResponse(Guid VehicleCategoryId, string VehicleCategoryName, decimal Price, int DurationMinutes);

public sealed record PackageResponse(
    Guid Id,
    Guid CategoryId,
    string Name,
    string? Description,
    string? ImageUrl,
    IReadOnlyList<string> Features,
    IReadOnlyList<PriceResponse> Prices);

public sealed record ExtraResponse(Guid Id, string Name, string? Description, IReadOnlyList<PriceResponse> Prices);

/// <summary>
/// Public catalog (guests may browse). Only active items are returned. Names and descriptions follow
/// the Accept-Language header (ar/en). Pass <c>vehicleCategoryId</c> to get only what can be booked for that vehicle.
/// </summary>
[Route("api/v1/catalog")]
[AllowAnonymous]
[Tags("Catalog")]
public sealed class CatalogController(CatalogQueryService catalog) : ApiControllerBase
{
    private static bool IsArabic => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";

    [HttpGet("categories")]
    public async Task<IEnumerable<LookupResponse>> Categories(CancellationToken ct) =>
        (await catalog.ActiveLookupsAsync<ServiceCategory>(ct)).Select(ToLookup);

    [HttpGet("packages")]
    public async Task<IEnumerable<PackageResponse>> Packages(Guid? categoryId, Guid? vehicleCategoryId, CancellationToken ct)
    {
        var result = await catalog.PackagesAsync(categoryId, vehicleCategoryId, null, ct);
        return result.Items.Select(p => ToPackage(p, result.VehicleCategories));
    }

    [HttpGet("packages/{id:guid}")]
    [ProducesResponseType<PackageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Package(Guid id, Guid? vehicleCategoryId, CancellationToken ct)
    {
        var result = await catalog.PackagesAsync(null, vehicleCategoryId, id, ct);
        return result.Items.Count == 0
            ? Failure(CatalogErrors.NotFound)
            : Ok(ToPackage(result.Items[0], result.VehicleCategories));
    }

    [HttpGet("extras")]
    public async Task<IEnumerable<ExtraResponse>> Extras(Guid? vehicleCategoryId, CancellationToken ct)
    {
        var result = await catalog.ExtrasAsync(vehicleCategoryId, ct);
        return result.Items.Select(e => new ExtraResponse(
            e.Id, Pick(e.NameEn, e.NameAr)!, Pick(e.DescriptionEn, e.DescriptionAr), ToPrices(e, result.VehicleCategories)));
    }

    [HttpGet("vehicle-categories")]
    public async Task<IEnumerable<LookupResponse>> VehicleCategories(CancellationToken ct) =>
        (await catalog.ActiveLookupsAsync<VehicleCategory>(ct)).Select(ToLookup);

    [HttpGet("vehicle-makes")]
    public async Task<IEnumerable<VehicleMakeResponse>> VehicleMakes(CancellationToken ct) =>
        (await catalog.ActiveLookupsAsync<VehicleMake>(ct)).Select(m => new VehicleMakeResponse(m.Id, Pick(m.NameEn, m.NameAr)!, m.LogoUrl));

    /// <summary>
    /// A make's logo. Logos for deactivated makes stay available so older cars and bookings keep theirs.
    /// The file name changes on every upload, so the response can be cached for good.
    /// </summary>
    [HttpGet("logos/{makeId}/{file}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Logo(string makeId, string file, [FromServices] IFileStorage storage, CancellationToken ct)
    {
        var key = $"{VehicleMakeLogos.KeyPrefix}{makeId}/{file}";
        if (!FileKeys.IsValid(key) || await storage.OpenReadAsync(key, ct) is not { } stream)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, ImageSniffer.ContentTypeFor(key));
    }

    [HttpGet("vehicle-makes/{makeId:guid}/models")]
    public async Task<IEnumerable<VehicleModelResponse>> VehicleModels(Guid makeId, CancellationToken ct) =>
        (await catalog.ActiveModelsAsync(makeId, ct)).Select(m => new VehicleModelResponse(m.Id, m.MakeId, Pick(m.NameEn, m.NameAr)!));

    [HttpGet("vehicle-colors")]
    public async Task<IEnumerable<LookupResponse>> VehicleColors(CancellationToken ct) =>
        (await catalog.ActiveLookupsAsync<VehicleColor>(ct)).Select(ToLookup);

    private static LookupResponse ToLookup(LookupItem item) => new(item.Id, Pick(item.NameEn, item.NameAr)!);

    private static PackageResponse ToPackage(ServicePackage p, IReadOnlyDictionary<Guid, VehicleCategory> vehicleCategories) => new(
        p.Id,
        p.CategoryId,
        Pick(p.NameEn, p.NameAr)!,
        Pick(p.DescriptionEn, p.DescriptionAr),
        p.ImageUrl,
        p.Features.Select(f => IsArabic ? f.Ar : f.En).ToList(),
        ToPrices(p, vehicleCategories));

    private static List<PriceResponse> ToPrices(ServiceOffering offering, IReadOnlyDictionary<Guid, VehicleCategory> vehicleCategories) =>
        offering.Prices
            .Where(price => vehicleCategories.ContainsKey(price.VehicleCategoryId))
            .Select(price => (price, category: vehicleCategories[price.VehicleCategoryId]))
            .OrderBy(x => x.category.SortOrder).ThenBy(x => x.category.NameEn)
            .Select(x => new PriceResponse(
                x.price.VehicleCategoryId,
                Pick(x.category.NameEn, x.category.NameAr)!,
                x.price.Price,
                x.price.DurationMinutes))
            .ToList();

    private static string? Pick(string? en, string? ar) => IsArabic ? ar ?? en : en ?? ar;
}
