using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Catalog.Domain;

public sealed record LookupFields(string NameEn, string NameAr, int SortOrder, bool IsActive);

/// <summary>
/// An admin-managed list entry with an English/Arabic name (vehicle categories, makes, models,
/// colors, service categories). Entries are deactivated rather than deleted so history stays valid.
/// </summary>
public abstract class LookupItem
{
    public Guid Id { get; private set; }

    public string NameEn { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public LocalizedText Name => new(NameEn, NameAr);

    protected void Initialize(LookupFields fields, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        CreatedAt = now;
        Apply(fields, now);
    }

    protected void Touch(DateTimeOffset now) => UpdatedAt = now;

    public void Apply(LookupFields fields, DateTimeOffset now)
    {
        NameEn = fields.NameEn;
        NameAr = fields.NameAr;
        SortOrder = fields.SortOrder;
        IsActive = fields.IsActive;
        UpdatedAt = now;
    }
}

/// <summary>Lets generic admin code create lookup entries of a concrete type.</summary>
public interface ICreatableLookup<TSelf> where TSelf : LookupItem
{
    static abstract TSelf Create(LookupFields fields, DateTimeOffset now);
}

/// <summary>Grouping for service packages, e.g. exterior wash, interior, steam, polishing, detailing.</summary>
public sealed class ServiceCategory : LookupItem, ICreatableLookup<ServiceCategory>
{
    private ServiceCategory() { }

    public static ServiceCategory Create(LookupFields fields, DateTimeOffset now)
    {
        var item = new ServiceCategory();
        item.Initialize(fields, now);
        return item;
    }
}

/// <summary>Drives price and duration (sedan, SUV, pickup, …).</summary>
public sealed class VehicleCategory : LookupItem, ICreatableLookup<VehicleCategory>
{
    private VehicleCategory() { }

    public static VehicleCategory Create(LookupFields fields, DateTimeOffset now)
    {
        var item = new VehicleCategory();
        item.Initialize(fields, now);
        return item;
    }
}

public sealed class VehicleMake : LookupItem, ICreatableLookup<VehicleMake>
{
    public const int MaxLogoKeyLength = 200;

    private VehicleMake() { }

    /// <summary>Storage key of the brand logo shown next to the customer's car (null = none).</summary>
    public string? LogoKey { get; private set; }

    /// <summary>Public, cacheable URL path of the logo. Each upload gets a new key, so the URL changes with the picture.</summary>
    public string? LogoUrl => VehicleMakeLogos.UrlFor(LogoKey);

    public void SetLogo(string? key, DateTimeOffset now)
    {
        LogoKey = key;
        Touch(now);
    }

    public static VehicleMake Create(LookupFields fields, DateTimeOffset now)
    {
        var item = new VehicleMake();
        item.Initialize(fields, now);
        return item;
    }
}

public sealed class VehicleColor : LookupItem, ICreatableLookup<VehicleColor>
{
    private VehicleColor() { }

    public static VehicleColor Create(LookupFields fields, DateTimeOffset now)
    {
        var item = new VehicleColor();
        item.Initialize(fields, now);
        return item;
    }
}

public sealed class VehicleModel : LookupItem
{
    private VehicleModel() { }

    public Guid MakeId { get; private set; }

    public static VehicleModel Create(Guid makeId, LookupFields fields, DateTimeOffset now)
    {
        var item = new VehicleModel { MakeId = makeId };
        item.Initialize(fields, now);
        return item;
    }

    public void Update(Guid makeId, LookupFields fields, DateTimeOffset now)
    {
        MakeId = makeId;
        Apply(fields, now);
    }
}
