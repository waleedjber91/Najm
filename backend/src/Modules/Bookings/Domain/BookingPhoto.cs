namespace Najm.Modules.Bookings.Domain;

public enum PhotoKind
{
    /// <summary>Vehicle condition on arrival, before any work.</summary>
    Before,

    /// <summary>Result after the service.</summary>
    After,
}

/// <summary>
/// Photo evidence taken by the assigned employee with the in-app camera. The file lives in private storage
/// (<see cref="StorageKey"/>); location and capture time come from the device.
/// </summary>
public sealed class BookingPhoto
{
    private BookingPhoto() { }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public PhotoKind Kind { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public string StorageKey { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long SizeBytes { get; private set; }

    /// <summary>When the device took the photo.</summary>
    public DateTimeOffset CapturedAt { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    public double? AccuracyMeters { get; private set; }

    public static BookingPhoto Create(
        Guid id,
        Guid bookingId,
        PhotoKind kind,
        Guid employeeId,
        Guid uploadedBy,
        string storageKey,
        string contentType,
        long sizeBytes,
        DateTimeOffset capturedAt,
        double? latitude,
        double? longitude,
        double? accuracyMeters,
        DateTimeOffset now) => new()
        {
            Id = id,
            BookingId = bookingId,
            Kind = kind,
            EmployeeId = employeeId,
            UploadedByUserId = uploadedBy,
            StorageKey = storageKey,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            CapturedAt = capturedAt,
            UploadedAt = now,
            Latitude = latitude,
            Longitude = longitude,
            AccuracyMeters = accuracyMeters,
        };
}
