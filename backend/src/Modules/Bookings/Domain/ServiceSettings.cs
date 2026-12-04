namespace Najm.Modules.Bookings.Domain;

public sealed record ServiceSettingsValues(
    int ArrivalRadiusMeters,
    int MaxGpsAccuracyMeters,
    int MinBeforePhotos,
    int MinAfterPhotos,
    int MaxPhotosPerKind,
    int MaxPhotoSizeMb,
    int OnTheWayLeadMinutes,
    int ContactVisibleBeforeMinutes);

/// <summary>Rules for the employee's on-site workflow (single row, admin-configurable).</summary>
public sealed class ServiceSettings
{
    public const int SingletonId = 1;

    private ServiceSettings() { }

    public int Id { get; private set; }

    /// <summary>Marking Arrived requires the phone within this distance of the booking pin.</summary>
    public int ArrivalRadiusMeters { get; private set; }

    /// <summary>A GPS fix less precise than this is rejected (retry, or ask an admin to override).</summary>
    public int MaxGpsAccuracyMeters { get; private set; }

    public int MinBeforePhotos { get; private set; }

    public int MinAfterPhotos { get; private set; }

    public int MaxPhotosPerKind { get; private set; }

    public int MaxPhotoSizeMb { get; private set; }

    /// <summary>How early before the appointment the employee may set off ("On the way").</summary>
    public int OnTheWayLeadMinutes { get; private set; }

    /// <summary>The assigned employee sees the customer's name and phone from this long before the start.</summary>
    public int ContactVisibleBeforeMinutes { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public ServiceSettingsValues Values => new(
        ArrivalRadiusMeters, MaxGpsAccuracyMeters, MinBeforePhotos, MinAfterPhotos, MaxPhotosPerKind, MaxPhotoSizeMb,
        OnTheWayLeadMinutes, ContactVisibleBeforeMinutes);

    public static ServiceSettings CreateDefault(DateTimeOffset now)
    {
        var settings = new ServiceSettings { Id = SingletonId };
        settings.Update(new ServiceSettingsValues(100, 50, 2, 2, 10, 10, 180, 120), now);
        return settings;
    }

    public static bool IsValid(ServiceSettingsValues v) =>
        v.ArrivalRadiusMeters is >= 20 and <= 2000
        && v.MaxGpsAccuracyMeters is >= 5 and <= 500
        && v.MinBeforePhotos is >= 0 and <= 10
        && v.MinAfterPhotos is >= 0 and <= 10
        && v.MaxPhotosPerKind is >= 1 and <= 20
        && v.MaxPhotosPerKind >= Math.Max(v.MinBeforePhotos, v.MinAfterPhotos)
        && v.MaxPhotoSizeMb is >= 1 and <= 25
        && v.OnTheWayLeadMinutes is >= 0 and <= 720
        && v.ContactVisibleBeforeMinutes is >= 0 and <= 1440;

    public void Update(ServiceSettingsValues v, DateTimeOffset now)
    {
        ArrivalRadiusMeters = v.ArrivalRadiusMeters;
        MaxGpsAccuracyMeters = v.MaxGpsAccuracyMeters;
        MinBeforePhotos = v.MinBeforePhotos;
        MinAfterPhotos = v.MinAfterPhotos;
        MaxPhotosPerKind = v.MaxPhotosPerKind;
        MaxPhotoSizeMb = v.MaxPhotoSizeMb;
        OnTheWayLeadMinutes = v.OnTheWayLeadMinutes;
        ContactVisibleBeforeMinutes = v.ContactVisibleBeforeMinutes;
        UpdatedAt = now;
    }
}
