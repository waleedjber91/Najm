using Najm.BuildingBlocks.Domain;
using Najm.Modules.Catalog.Domain;

namespace Najm.Modules.Catalog.Application;

/// <summary>Input checks shared by catalog admin operations. Each returns the cleaned value or an error.</summary>
public static class CatalogValidation
{
    public static Result<LookupFields> Lookup(string? nameEn, string? nameAr, int sortOrder, bool isActive)
    {
        if (!TryName(nameEn, out var en) || !TryName(nameAr, out var ar))
        {
            return CatalogErrors.NameInvalid;
        }

        if (sortOrder is < 0 or > 10_000)
        {
            return CatalogErrors.SortOrderInvalid;
        }

        return new LookupFields(en, ar, sortOrder, isActive);
    }

    public static Result<OfferingContent> Content(
        string? nameEn, string? nameAr, string? descriptionEn, string? descriptionAr, int sortOrder, bool isActive)
    {
        var lookup = Lookup(nameEn, nameAr, sortOrder, isActive);
        if (!lookup.IsSuccess)
        {
            return lookup.Error;
        }

        var descEn = TextNormalization.TrimToNull(descriptionEn);
        var descAr = TextNormalization.TrimToNull(descriptionAr);
        if (descEn?.Length > CatalogErrors.MaxDescriptionLength || descAr?.Length > CatalogErrors.MaxDescriptionLength)
        {
            return CatalogErrors.DescriptionInvalid;
        }

        var fields = lookup.Value;
        return new OfferingContent(fields.NameEn, fields.NameAr, descEn, descAr, sortOrder, isActive);
    }

    public static Result<IReadOnlyList<PackageFeature>> Features(IReadOnlyList<PackageFeature>? features)
    {
        if (features is null || features.Count == 0)
        {
            return Result<IReadOnlyList<PackageFeature>>.Success([]);
        }

        if (features.Count > CatalogErrors.MaxFeatures)
        {
            return CatalogErrors.FeaturesInvalid;
        }

        var cleaned = new List<PackageFeature>(features.Count);
        foreach (var feature in features)
        {
            var en = TextNormalization.TrimToNull(feature?.En);
            var ar = TextNormalization.TrimToNull(feature?.Ar);
            if (en is null || ar is null || en.Length > CatalogErrors.MaxFeatureLength || ar.Length > CatalogErrors.MaxFeatureLength)
            {
                return CatalogErrors.FeaturesInvalid;
            }

            cleaned.Add(new PackageFeature(en, ar));
        }

        return cleaned;
    }

    public static Result<string?> ImageUrl(string? imageUrl)
    {
        var trimmed = TextNormalization.TrimToNull(imageUrl);
        if (trimmed is null)
        {
            return Result<string?>.Success(null);
        }

        return trimmed.Length <= 500
               && Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
               && uri.Scheme == Uri.UriSchemeHttps
            ? trimmed
            : CatalogErrors.ImageUrlInvalid;
    }

    /// <summary>Shape checks only; the caller verifies the vehicle categories exist.</summary>
    public static Result<IReadOnlyList<PriceInput>> Prices(IReadOnlyList<PriceInput>? prices)
    {
        if (prices is null || prices.Count == 0)
        {
            return Result<IReadOnlyList<PriceInput>>.Success([]);
        }

        var valid = prices.Count <= 50
                    && prices.Select(p => p.VehicleCategoryId).Distinct().Count() == prices.Count
                    && prices.All(p =>
                        p.Price > 0
                        && p.Price <= CatalogErrors.MaxPrice
                        && decimal.Round(p.Price, 3) == p.Price
                        && p.DurationMinutes is >= CatalogErrors.MinDurationMinutes and <= CatalogErrors.MaxDurationMinutes);

        return valid ? Result<IReadOnlyList<PriceInput>>.Success(prices) : CatalogErrors.PricesInvalid;
    }

    private static bool TryName(string? value, out string name)
    {
        name = value?.Trim() ?? string.Empty;
        return name.Length is > 0 and <= CatalogErrors.MaxNameLength;
    }
}
