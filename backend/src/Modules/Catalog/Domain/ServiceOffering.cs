namespace Najm.Modules.Catalog.Domain;

/// <summary>Price (JOD, 3 decimals) and duration of a package or extra for one vehicle category.</summary>
public sealed class VehiclePrice
{
    private VehiclePrice() { }

    public VehiclePrice(Guid vehicleCategoryId, decimal price, int durationMinutes)
    {
        VehicleCategoryId = vehicleCategoryId;
        Price = price;
        DurationMinutes = durationMinutes;
    }

    public Guid VehicleCategoryId { get; private set; }

    public decimal Price { get; private set; }

    public int DurationMinutes { get; private set; }

    internal void Update(decimal price, int durationMinutes)
    {
        Price = price;
        DurationMinutes = durationMinutes;
    }
}

public sealed record PriceInput(Guid VehicleCategoryId, decimal Price, int DurationMinutes);

public sealed record PackageFeature(string En, string Ar);

public sealed record OfferingContent(
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int SortOrder,
    bool IsActive);

/// <summary>Shared shape of packages and extras: bilingual content plus per-vehicle-category pricing.</summary>
public abstract class ServiceOffering
{
    private readonly List<VehiclePrice> _prices = [];

    public Guid Id { get; private set; }

    public string NameEn { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string? DescriptionEn { get; private set; }

    public string? DescriptionAr { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<VehiclePrice> Prices => _prices;

    public VehiclePrice? PriceFor(Guid vehicleCategoryId) =>
        _prices.FirstOrDefault(p => p.VehicleCategoryId == vehicleCategoryId);

    protected void Initialize(DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        CreatedAt = now;
    }

    protected void ApplyContent(OfferingContent content, IReadOnlyCollection<PriceInput> prices, DateTimeOffset now)
    {
        NameEn = content.NameEn;
        NameAr = content.NameAr;
        DescriptionEn = content.DescriptionEn;
        DescriptionAr = content.DescriptionAr;
        SortOrder = content.SortOrder;
        IsActive = content.IsActive;
        UpdatedAt = now;

        // Update rows in place (keyed by vehicle category) rather than replacing them.
        _prices.RemoveAll(existing => prices.All(p => p.VehicleCategoryId != existing.VehicleCategoryId));
        foreach (var input in prices)
        {
            var existing = PriceFor(input.VehicleCategoryId);
            if (existing is null)
            {
                _prices.Add(new VehiclePrice(input.VehicleCategoryId, input.Price, input.DurationMinutes));
            }
            else
            {
                existing.Update(input.Price, input.DurationMinutes);
            }
        }
    }
}

public sealed class ServicePackage : ServiceOffering
{
    private ServicePackage() { }

    public Guid CategoryId { get; private set; }

    public string? ImageUrl { get; private set; }

    /// <summary>Bullet points shown on the package card ("Exterior hand wash", …).</summary>
    public List<PackageFeature> Features { get; private set; } = [];

    public static ServicePackage Create(
        Guid categoryId,
        OfferingContent content,
        string? imageUrl,
        IReadOnlyList<PackageFeature> features,
        IReadOnlyCollection<PriceInput> prices,
        DateTimeOffset now)
    {
        var package = new ServicePackage();
        package.Initialize(now);
        package.Update(categoryId, content, imageUrl, features, prices, now);
        return package;
    }

    public void Update(
        Guid categoryId,
        OfferingContent content,
        string? imageUrl,
        IReadOnlyList<PackageFeature> features,
        IReadOnlyCollection<PriceInput> prices,
        DateTimeOffset now)
    {
        CategoryId = categoryId;
        ImageUrl = imageUrl;
        Features = [.. features];
        ApplyContent(content, prices, now);
    }
}

/// <summary>Optional add-on (e.g. engine bay cleaning) bookable with any package.</summary>
public sealed class ServiceExtra : ServiceOffering
{
    private ServiceExtra() { }

    public static ServiceExtra Create(OfferingContent content, IReadOnlyCollection<PriceInput> prices, DateTimeOffset now)
    {
        var extra = new ServiceExtra();
        extra.Initialize(now);
        extra.ApplyContent(content, prices, now);
        return extra;
    }

    public void Update(OfferingContent content, IReadOnlyCollection<PriceInput> prices, DateTimeOffset now) =>
        ApplyContent(content, prices, now);
}
