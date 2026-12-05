using System.Globalization;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Storage;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Bookings.Application;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Catalog.Contracts;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Bookings.Api;

// ---- requests ----

/// <summary>Either <c>addressId</c> (saved address) or <c>latitude</c>/<c>longitude</c> (GPS or map pin).</summary>
public sealed record LocationBody(Guid? AddressId, double? Latitude, double? Longitude, string? Notes);

public sealed record BookingItemBody(Guid VehicleId, Guid PackageId, IReadOnlyList<Guid>? ExtraIds, DateTimeOffset StartsAt);

/// <summary>One item per vehicle; all items share the location. Items may use the same or different start times.</summary>
/// <param name="CouponCode">Optional discount code for the whole checkout.</param>
public sealed record CreateBookingBody(LocationBody Location, IReadOnlyList<BookingItemBody> Items, string? Notes, string? CouponCode = null);

public sealed record AdminCreateBookingBody(
    Guid CustomerId, LocationBody Location, IReadOnlyList<BookingItemBody> Items, string? Notes, string? CouponCode = null);

public sealed record AdminQuoteBody(Guid CustomerId, IReadOnlyList<QuoteItemInput> Items, string? CouponCode);

public sealed record CancelBody(string? Reason);

public sealed record RescheduleBody(DateTimeOffset StartsAt, string? Reason);

/// <summary><c>employeeId</c> null = choose automatically.</summary>
public sealed record AssignBody(Guid? EmployeeId, string? Reason);

// ---- responses ----

/// <summary><c>makeId</c> matches <c>/catalog/vehicle-makes</c> (for the make's logo); null for bookings made before it was kept.</summary>
public sealed record BookingVehicleResponse(
    Guid Id, string PlateNumber, int Year, string Category, string Make, string Model, string Color, Guid? MakeId);

public sealed record BookingLocationResponse(
    double Latitude,
    double Longitude,
    Guid ServiceAreaId,
    string ServiceArea,
    Guid? AddressId,
    string? Label,
    string? Street,
    string? BuildingNumber,
    string? Floor,
    string? Apartment,
    string? Landmark,
    string? AccessInstructions,
    string? GateCode,
    string? ParkingDetails,
    string? Notes);

public sealed record BookingLineResponse(BookingLineKind Kind, Guid ItemId, string Name, decimal Price, int DurationMinutes);

/// <param name="CanChange">Whether the customer may cancel/reschedule in the app right now.</param>
/// <param name="ChangeDeadline">Self-service changes are possible until this time; after it, contact support.</param>
public sealed record BookingResponse(
    Guid Id,
    string Reference,
    Guid GroupId,
    BookingStatus Status,
    PaymentStatus PaymentStatus,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int DurationMinutes,
    decimal TotalPrice,
    BookingVehicleResponse Vehicle,
    BookingLocationResponse Location,
    IReadOnlyList<BookingLineResponse> Lines,
    string? Notes,
    bool CanChange,
    DateTimeOffset ChangeDeadline,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? OnTheWayAt,
    DateTimeOffset? ArrivedAt,
    DateTimeOffset? ServiceStartedAt,
    DateTimeOffset? CompletedAt,
    decimal Subtotal,
    decimal Discount,
    string? CouponCode);

/// <param name="Url">Short-lived signed link (relative to the API host); request the booking again for a fresh one.</param>
/// <param name="DistanceMeters">How far from the booking pin the photo was taken, when the phone reported a location.</param>
public sealed record PhotoResponse(
    Guid Id,
    PhotoKind Kind,
    string Url,
    DateTimeOffset CapturedAt,
    DateTimeOffset UploadedAt,
    double? Latitude,
    double? Longitude,
    double? AccuracyMeters,
    double? DistanceMeters);

/// <param name="Overridden">Confirmed by an admin without a valid GPS fix; see <c>OverrideReason</c>.</param>
public sealed record ArrivalResponse(
    double? Latitude, double? Longitude, double? AccuracyMeters, double? DistanceMeters, bool Overridden, string? OverrideReason);

public sealed record CreateBookingResponse(Guid GroupId, IReadOnlyList<BookingResponse> Bookings);

public sealed record PersonRef(Guid Id, string? Name, string? Mobile);

public sealed record EmployeeRef(Guid Id, string Code, string Name);

public sealed record AdminBookingListItem(
    Guid Id,
    string Reference,
    Guid GroupId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    BookingStatus Status,
    PaymentStatus PaymentStatus,
    PersonRef Customer,
    string PlateNumber,
    string Vehicle,
    string ServiceArea,
    string Package,
    decimal TotalPrice,
    EmployeeRef? Employee,
    bool NeedsAttention,
    string? AttentionReason);

public sealed record StatusChangeResponse(BookingStatus? From, BookingStatus To, ActorRole ActorRole, Guid? ActorUserId, string? Reason, DateTimeOffset At);

public sealed record AssignmentChangeResponse(
    AssignmentChangeKind Kind,
    EmployeeRef? FromEmployee,
    EmployeeRef? ToEmployee,
    DateTimeOffset? FromStartsAt,
    DateTimeOffset? ToStartsAt,
    ActorRole ActorRole,
    Guid? ActorUserId,
    string? Reason,
    DateTimeOffset At);

public sealed record AdminBookingResponse(
    BookingResponse Booking,
    PersonRef Customer,
    EmployeeRef? Employee,
    bool NeedsAttention,
    string? AttentionReason,
    string? CancellationReason,
    IReadOnlyList<StatusChangeResponse> StatusHistory,
    IReadOnlyList<AssignmentChangeResponse> AssignmentHistory,
    ArrivalResponse? Arrival,
    IReadOnlyList<PhotoResponse> Photos,
    RatingResponse? Rating);

public sealed record RatingResponse(int Score, string? Comment, DateTimeOffset CreatedAt);

public sealed record RatingBody(int Score, string? Comment);

public sealed record AdminRatingItem(
    Guid BookingId,
    string Reference,
    int Score,
    string? Comment,
    DateTimeOffset CreatedAt,
    DateTimeOffset StartsAt,
    PersonRef Customer,
    EmployeeRef? Employee);

/// <param name="Distribution">Number of 1-, 2-, 3-, 4- and 5-star ratings.</param>
public sealed record RatingSummaryResponse(int Count, double? Average, IReadOnlyList<int> Distribution);

public sealed record AdminRatingPage(IReadOnlyList<AdminRatingItem> Items, int Total, int Page, int PageSize, RatingSummaryResponse Summary);

public sealed record QuoteBody(IReadOnlyList<QuoteItemInput> Items, string? CouponCode);

public sealed record QuoteItemResponse(
    Guid VehicleId, IReadOnlyList<QuoteLineResponse> Lines, int DurationMinutes, decimal Subtotal, decimal Discount, decimal Total);

public sealed record QuoteLineResponse(QuoteLineKind Kind, Guid ItemId, string Name, decimal Price, int DurationMinutes);

public sealed record QuoteResponse(IReadOnlyList<QuoteItemResponse> Items, decimal Subtotal, decimal Discount, decimal Total, string? CouponCode);

// ---- employee app ----

/// <summary>Customer contact, shown to the assigned employee only around the visit.</summary>
public sealed record CustomerContactResponse(string? Name, string? Mobile);

public sealed record JobRequirementsResponse(int MinBeforePhotos, int MinAfterPhotos, int MaxPhotosPerKind, int ArrivalRadiusMeters, int MaxGpsAccuracyMeters);

public sealed record EmployeeJobListItem(
    Guid Id,
    string Reference,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    BookingStatus Status,
    PaymentStatus PaymentStatus,
    decimal AmountDue,
    string PlateNumber,
    string Vehicle,
    string Package,
    string ServiceArea,
    string? Address,
    double Latitude,
    double Longitude,
    bool NeedsAttention,
    Guid? MakeId);

/// <param name="Customer">Null until the contact window opens (see service settings) and after the job ends.</param>
/// <param name="CanSetOffFrom">Earliest time "On the way" is accepted.</param>
public sealed record EmployeeJobResponse(
    BookingResponse Job,
    CustomerContactResponse? Customer,
    bool NeedsAttention,
    DateTimeOffset CanSetOffFrom,
    JobRequirementsResponse Requirements,
    ArrivalResponse? Arrival,
    IReadOnlyList<PhotoResponse> Photos);

public sealed record GpsBody(double? Latitude, double? Longitude, double? AccuracyMeters);

public sealed record ReasonBody(string? Reason);

public sealed record ServiceSettingsBody(
    int ArrivalRadiusMeters,
    int MaxGpsAccuracyMeters,
    int MinBeforePhotos,
    int MinAfterPhotos,
    int MaxPhotosPerKind,
    int MaxPhotoSizeMb,
    int OnTheWayLeadMinutes,
    int ContactVisibleBeforeMinutes);

public sealed record AdminBookingPage(IReadOnlyList<AdminBookingListItem> Items, int Total, int Page, int PageSize);

public sealed record BookingSummaryResponse(DateOnly Date, int Total, IReadOnlyDictionary<BookingStatus, int> ByStatus, int NeedsAttention);

public sealed record AdminCreateBookingResponse(Guid GroupId, IReadOnlyList<AdminBookingResponse> Bookings);

/// <summary>Maps bookings to responses: names follow Accept-Language, times are business local time.</summary>
public sealed class BookingMapper(
    BusinessTime time, IEmployeeDirectory employees, ICustomerAssets customers, IUserDirectory users, SignedFileUrls urls)
{
    private static string L(LocalizedText text) => text.Get(CultureInfo.CurrentUICulture);

    public BookingResponse ToResponse(Booking b, TimeSpan cutoff, DateTimeOffset now)
    {
        var v = b.Vehicle;
        var l = b.Location;
        return new BookingResponse(
            b.Id,
            b.Reference,
            b.GroupId,
            b.Status,
            b.PaymentStatus,
            time.ToLocal(b.StartsAt),
            time.ToLocal(b.EndsAt),
            b.DurationMinutes,
            b.TotalPrice,
            new BookingVehicleResponse(v.VehicleId, v.PlateNumber, v.Year, L(v.Category), L(v.Make), L(v.Model), L(v.Color), v.MakeId),
            new BookingLocationResponse(
                b.Latitude, b.Longitude, b.ServiceAreaId, L(b.ServiceAreaName), l.AddressId, l.Label, l.Street,
                l.BuildingNumber, l.Floor, l.Apartment, l.Landmark, l.AccessInstructions, l.GateCode, l.ParkingDetails, l.Notes),
            b.Lines.Select(x => new BookingLineResponse(x.Kind, x.ItemId, L(x.Name), x.Price, x.DurationMinutes)).ToList(),
            b.CustomerNotes,
            BookingService.CustomerCanChange(b, cutoff, now),
            time.ToLocal(b.StartsAt - cutoff),
            time.ToLocal(b.CreatedAt),
            Local(b.CancelledAt),
            Local(b.OnTheWayAt),
            Local(b.ArrivedAt),
            Local(b.ServiceStartedAt),
            Local(b.CompletedAt),
            b.Subtotal,
            b.DiscountAmount,
            b.CouponCode);
    }

    public PhotoResponse ToPhoto(BookingPhoto p, Booking b) => new(
        p.Id,
        p.Kind,
        urls.Create(p.StorageKey),
        time.ToLocal(p.CapturedAt),
        time.ToLocal(p.UploadedAt),
        p.Latitude,
        p.Longitude,
        p.AccuracyMeters,
        p is { Latitude: { } lat, Longitude: { } lng } ? Math.Round(GeoMath.DistanceMeters(lat, lng, b.Latitude, b.Longitude), 1) : null);

    public static ArrivalResponse? ToArrival(Booking b) => b.Arrival is { } a
        ? new ArrivalResponse(a.Latitude, a.Longitude, a.AccuracyMeters, a.DistanceMeters, a.Overridden, a.OverrideReason)
        : null;

    public EmployeeJobListItem ToEmployeeListItem(Booking b) => new(
        b.Id,
        b.Reference,
        time.ToLocal(b.StartsAt),
        time.ToLocal(b.EndsAt),
        b.Status,
        b.PaymentStatus,
        b.TotalPrice,
        b.PlateNumber,
        $"{L(b.Vehicle.Make)} {L(b.Vehicle.Model)} · {L(b.Vehicle.Color)}",
        PackageName(b),
        L(b.ServiceAreaName),
        string.Join(" · ", new[] { b.Location.Label, b.Location.Street, b.Location.BuildingNumber }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } address
            ? address
            : null,
        b.Latitude,
        b.Longitude,
        b.NeedsAttention,
        b.Vehicle.MakeId);

    public async Task<EmployeeJobResponse> ToEmployeeJobAsync(
        Booking b, IReadOnlyList<BookingPhoto> photos, ServiceSettings settings, TimeSpan cutoff, DateTimeOffset now, CancellationToken ct)
    {
        CustomerContactResponse? contact = null;
        if (b.IsActive && now >= b.StartsAt.AddMinutes(-settings.ContactVisibleBeforeMinutes))
        {
            var refs = await LoadRefsAsync([b], ct);
            var person = refs.Customer(b.CustomerId);
            contact = new CustomerContactResponse(person.Name, person.Mobile);
        }

        return new EmployeeJobResponse(
            ToResponse(b, cutoff, now),
            contact,
            b.NeedsAttention,
            time.ToLocal(b.StartsAt.AddMinutes(-settings.OnTheWayLeadMinutes)),
            new JobRequirementsResponse(
                settings.MinBeforePhotos, settings.MinAfterPhotos, settings.MaxPhotosPerKind, settings.ArrivalRadiusMeters, settings.MaxGpsAccuracyMeters),
            ToArrival(b),
            photos.Select(p => ToPhoto(p, b)).ToList());
    }

    private DateTimeOffset? Local(DateTimeOffset? value) => value is { } v ? time.ToLocal(v) : null;

    private static string PackageName(Booking b) =>
        b.Lines.FirstOrDefault(x => x.Kind == BookingLineKind.Package) is { } package ? L(package.Name) : string.Empty;

    public async Task<IReadOnlyList<AdminBookingListItem>> ToListItemsAsync(IReadOnlyList<Booking> bookings, CancellationToken ct)
    {
        var refs = await LoadRefsAsync(bookings, ct);
        return bookings.Select(b => new AdminBookingListItem(
            b.Id,
            b.Reference,
            b.GroupId,
            time.ToLocal(b.StartsAt),
            time.ToLocal(b.EndsAt),
            b.Status,
            b.PaymentStatus,
            refs.Customer(b.CustomerId),
            b.PlateNumber,
            $"{L(b.Vehicle.Make)} {L(b.Vehicle.Model)} · {L(b.Vehicle.Color)}",
            L(b.ServiceAreaName),
            PackageName(b),
            b.TotalPrice,
            refs.Employee(b.EmployeeId),
            b.NeedsAttention,
            b.AttentionReason)).ToList();
    }

    public static RatingResponse? ToRating(ServiceRating? r) => r is null ? null : new RatingResponse(r.Score, r.Comment, r.CreatedAt);

    public static QuoteResponse ToQuote(PriceQuote q) => new(
        q.Items.Select(i => new QuoteItemResponse(
            i.VehicleId,
            i.Quote.Lines.Select(l => new QuoteLineResponse(l.Kind, l.ItemId, L(l.Name), l.Price, l.DurationMinutes)).ToList(),
            i.Quote.TotalDurationMinutes,
            i.Subtotal,
            i.Discount,
            i.Total)).ToList(),
        q.Subtotal,
        q.Discount,
        q.Total,
        q.CouponCode);

    public async Task<AdminRatingPage> ToRatingPageAsync(RatingPage page, int pageNumber, int pageSize, CancellationToken ct)
    {
        var refs = await LoadRefsAsync(page.Items.Select(x => x.Booking).ToList(), ct);
        return new AdminRatingPage(
            page.Items.Select(x => new AdminRatingItem(
                x.Booking.Id, x.Booking.Reference, x.Rating.Score, x.Rating.Comment, time.ToLocal(x.Rating.CreatedAt),
                time.ToLocal(x.Booking.StartsAt), refs.Customer(x.Booking.CustomerId), refs.Employee(x.Rating.EmployeeId))).ToList(),
            page.Total,
            pageNumber,
            pageSize,
            new RatingSummaryResponse(page.Summary.Count, page.Summary.Average, page.Summary.Distribution));
    }

    public async Task<AdminBookingResponse> ToAdminResponseAsync(
        Booking b, IReadOnlyList<BookingPhoto> photos, TimeSpan cutoff, DateTimeOffset now, CancellationToken ct, ServiceRating? rating = null)
    {
        var refs = await LoadRefsAsync([b], ct);
        return new AdminBookingResponse(
            ToResponse(b, cutoff, now),
            refs.Customer(b.CustomerId),
            refs.Employee(b.EmployeeId),
            b.NeedsAttention,
            b.AttentionReason,
            b.CancellationReason,
            b.StatusHistory.OrderBy(c => c.At)
                .Select(c => new StatusChangeResponse(c.FromStatus, c.ToStatus, c.ActorRole, c.ActorUserId, c.Reason, time.ToLocal(c.At)))
                .ToList(),
            b.AssignmentHistory.OrderBy(c => c.At)
                .Select(c => new AssignmentChangeResponse(
                    c.Kind,
                    c.FromEmployeeId is { } from ? refs.Employee(from) : null,
                    c.ToEmployeeId is { } to ? refs.Employee(to) : null,
                    Local(c.FromStartsAt),
                    Local(c.ToStartsAt),
                    c.ActorRole,
                    c.ActorUserId,
                    c.Reason,
                    time.ToLocal(c.At)))
                .ToList(),
            ToArrival(b),
            photos.Select(p => ToPhoto(p, b)).ToList(),
            ToRating(rating));
    }

    private async Task<Refs> LoadRefsAsync(IReadOnlyList<Booking> bookings, CancellationToken ct)
    {
        var employeeIds = bookings
            .SelectMany(b => b.AssignmentHistory.SelectMany(c => new[] { c.FromEmployeeId, c.ToEmployeeId }).Append(b.EmployeeId))
            .OfType<Guid>().Distinct().ToList();
        var customerIds = bookings.Select(b => b.CustomerId).Distinct().ToList();
        return new Refs(
            await employees.GetAsync(employeeIds, ct),
            await customers.GetProfilesAsync(customerIds, ct),
            await users.GetAsync(customerIds, ct));
    }

    private sealed record Refs(
        IReadOnlyDictionary<Guid, EmployeeInfo> Employees,
        IReadOnlyDictionary<Guid, CustomerProfileInfo> Profiles,
        IReadOnlyDictionary<Guid, UserSummary> Users)
    {
        public EmployeeRef? Employee(Guid id) =>
            Employees.TryGetValue(id, out var e) ? new EmployeeRef(e.Id, e.EmployeeCode, e.FullName) : null;

        public PersonRef Customer(Guid id) => new(
            id,
            Profiles.TryGetValue(id, out var p) ? p.FullName : null,
            Users.TryGetValue(id, out var u) ? u.MobileNumber : null);
    }
}
