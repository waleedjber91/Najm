using System.Globalization;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.Modules.Bookings.Application;
using Najm.Modules.Bookings.Domain;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Bookings.Api;

// ---- requests ----

/// <summary>Either <c>addressId</c> (saved address) or <c>latitude</c>/<c>longitude</c> (GPS or map pin).</summary>
public sealed record LocationBody(Guid? AddressId, double? Latitude, double? Longitude, string? Notes);

public sealed record BookingItemBody(Guid VehicleId, Guid PackageId, IReadOnlyList<Guid>? ExtraIds, DateTimeOffset StartsAt);

/// <summary>One item per vehicle; all items share the location. Items may use the same or different start times.</summary>
public sealed record CreateBookingBody(LocationBody Location, IReadOnlyList<BookingItemBody> Items, string? Notes);

public sealed record AdminCreateBookingBody(Guid CustomerId, LocationBody Location, IReadOnlyList<BookingItemBody> Items, string? Notes);

public sealed record CancelBody(string? Reason);

public sealed record RescheduleBody(DateTimeOffset StartsAt, string? Reason);

/// <summary><c>employeeId</c> null = choose automatically.</summary>
public sealed record AssignBody(Guid? EmployeeId, string? Reason);

// ---- responses ----

public sealed record BookingVehicleResponse(
    Guid Id, string PlateNumber, int Year, string Category, string Make, string Model, string Color);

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
    DateTimeOffset? CancelledAt);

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
    IReadOnlyList<AssignmentChangeResponse> AssignmentHistory);

public sealed record AdminBookingPage(IReadOnlyList<AdminBookingListItem> Items, int Total, int Page, int PageSize);

public sealed record BookingSummaryResponse(DateOnly Date, int Total, IReadOnlyDictionary<BookingStatus, int> ByStatus, int NeedsAttention);

public sealed record AdminCreateBookingResponse(Guid GroupId, IReadOnlyList<AdminBookingResponse> Bookings);

/// <summary>Maps bookings to responses: names follow Accept-Language, times are business local time.</summary>
public sealed class BookingMapper(BusinessTime time, IEmployeeDirectory employees, ICustomerAssets customers, IUserDirectory users)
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
            new BookingVehicleResponse(v.VehicleId, v.PlateNumber, v.Year, L(v.Category), L(v.Make), L(v.Model), L(v.Color)),
            new BookingLocationResponse(
                b.Latitude, b.Longitude, b.ServiceAreaId, L(b.ServiceAreaName), l.AddressId, l.Label, l.Street,
                l.BuildingNumber, l.Floor, l.Apartment, l.Landmark, l.AccessInstructions, l.GateCode, l.ParkingDetails, l.Notes),
            b.Lines.Select(x => new BookingLineResponse(x.Kind, x.ItemId, L(x.Name), x.Price, x.DurationMinutes)).ToList(),
            b.CustomerNotes,
            BookingService.CustomerCanChange(b, cutoff, now),
            time.ToLocal(b.StartsAt - cutoff),
            time.ToLocal(b.CreatedAt),
            b.CancelledAt is { } cancelled ? time.ToLocal(cancelled) : null);
    }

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
            b.Lines.FirstOrDefault(x => x.Kind == BookingLineKind.Package) is { } package ? L(package.Name) : string.Empty,
            b.TotalPrice,
            refs.Employee(b.EmployeeId),
            b.NeedsAttention,
            b.AttentionReason)).ToList();
    }

    public async Task<AdminBookingResponse> ToAdminResponseAsync(Booking b, TimeSpan cutoff, DateTimeOffset now, CancellationToken ct)
    {
        var refs = await LoadRefsAsync([b], ct);
        DateTimeOffset? Local(DateTimeOffset? value) => value is { } v ? time.ToLocal(v) : null;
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
                .ToList());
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
