using Najm.BuildingBlocks.Domain;
using Najm.Modules.Catalog.Application;
using Najm.Modules.Catalog.Contracts;

namespace Najm.Modules.Catalog.Infrastructure;

internal sealed class ServiceQuoter(CatalogQueryService catalog) : IServiceQuoter
{
    public static readonly Error PackageUnavailable = new(
        "catalog.package_unavailable", ErrorType.Validation,
        new("This package isn't available for the selected vehicle.", "هذه الباقة غير متاحة للمركبة المختارة."));

    public static readonly Error ExtraUnavailable = new(
        "catalog.extra_unavailable", ErrorType.Validation,
        new("One of the selected extras isn't available for this vehicle.", "إحدى الإضافات المختارة غير متاحة لهذه المركبة."));

    public async Task<Result<ServiceQuote>> QuoteAsync(
        Guid vehicleCategoryId, Guid packageId, IReadOnlyCollection<Guid> extraIds, CancellationToken ct)
    {
        // The public catalog queries already apply every "is it bookable for this vehicle" rule.
        var packages = await catalog.PackagesAsync(null, vehicleCategoryId, packageId, ct);
        var package = packages.Items.SingleOrDefault();
        var packagePrice = package?.PriceFor(vehicleCategoryId);
        if (package is null || packagePrice is null)
        {
            return PackageUnavailable;
        }

        var lines = new List<QuoteLine>
        {
            new(QuoteLineKind.Package, package.Id, new LocalizedText(package.NameEn, package.NameAr), packagePrice.Price, packagePrice.DurationMinutes),
        };

        var distinctExtras = extraIds.Distinct().ToList();
        if (distinctExtras.Count > 0)
        {
            var extras = (await catalog.ExtrasAsync(vehicleCategoryId, ct)).Items.ToDictionary(e => e.Id);
            foreach (var extraId in distinctExtras)
            {
                var price = extras.TryGetValue(extraId, out var extra) ? extra.PriceFor(vehicleCategoryId) : null;
                if (extra is null || price is null)
                {
                    return ExtraUnavailable;
                }

                lines.Add(new QuoteLine(QuoteLineKind.Extra, extra.Id, new LocalizedText(extra.NameEn, extra.NameAr), price.Price, price.DurationMinutes));
            }
        }

        return new ServiceQuote(vehicleCategoryId, lines);
    }
}
