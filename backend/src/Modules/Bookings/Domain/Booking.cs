using System.Security.Cryptography;
using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Bookings.Domain;

/// <summary>Service progress. <c>Confirmed</c> means capacity is reserved and an employee is assigned.</summary>
public enum BookingStatus
{
    Confirmed,
    OnTheWay,
    Arrived,
    ServiceStarted,
    Completed,
    Cancelled,
    CustomerUnavailable,
}

/// <summary>Kept separate from <see cref="BookingStatus"/>: cash may be collected before or after the service.</summary>
public enum PaymentStatus
{
    Unpaid,
    Paid,
}

public enum ActorRole
{
    Customer,
    Admin,
    Employee,
    System,
}

/// <summary>Who made a change; <c>UserId</c> is null for automatic (system) changes.</summary>
public sealed record BookingActor(Guid? UserId, ActorRole Role)
{
    public static readonly BookingActor System = new(null, ActorRole.System);

    public static BookingActor Customer(Guid userId) => new(userId, ActorRole.Customer);

    public static BookingActor Admin(Guid userId) => new(userId, ActorRole.Admin);

    public static BookingActor Employee(Guid userId) => new(userId, ActorRole.Employee);
}

/// <summary>
/// The arrival check: where the employee's phone was when they marked Arrived, and how far that is from the booking pin.
/// <c>Overridden</c> means an admin confirmed the arrival without a valid GPS fix (with a reason).
/// </summary>
public sealed record ArrivalCheck(
    double? Latitude,
    double? Longitude,
    double? AccuracyMeters,
    double? DistanceMeters,
    bool Overridden,
    string? OverrideReason);

public enum BookingLineKind
{
    Package,
    Extra,
}

/// <summary>Price/duration snapshot of the package or an extra at booking time.</summary>
public sealed record BookingLine(BookingLineKind Kind, Guid ItemId, LocalizedText Name, decimal Price, int DurationMinutes);

/// <summary>The vehicle as it was when booked (later edits to the customer's vehicle do not change the booking).</summary>
public sealed record VehicleSnapshot(
    Guid VehicleId,
    Guid VehicleCategoryId,
    string PlateNumber,
    int Year,
    LocalizedText Category,
    LocalizedText Make,
    LocalizedText Model,
    LocalizedText Color,
    Guid? MakeId = null);

/// <summary>Where the service happens, copied from a saved address or a map pin.</summary>
public sealed record LocationSnapshot(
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

/// <summary>Bookings created together in one customer flow (e.g. several vehicles). Carries the idempotency key.</summary>
public sealed class BookingGroup
{
    private BookingGroup() { }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static BookingGroup Create(Guid customerId, string? idempotencyKey, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        CustomerId = customerId,
        IdempotencyKey = idempotencyKey,
        CreatedAt = now,
    };
}

public sealed class BookingStatusChange
{
    private BookingStatusChange() { }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public BookingStatus? FromStatus { get; private set; }

    public BookingStatus ToStatus { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public ActorRole ActorRole { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset At { get; private set; }

    internal static BookingStatusChange Create(Guid bookingId, BookingStatus? from, BookingStatus to, BookingActor actor, string? reason, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        BookingId = bookingId,
        FromStatus = from,
        ToStatus = to,
        ActorUserId = actor.UserId,
        ActorRole = actor.Role,
        Reason = reason,
        At = now,
    };
}

public enum AssignmentChangeKind
{
    /// <summary>First assignment when the booking was confirmed.</summary>
    Assigned,

    /// <summary>Moved to another employee (or re-planned to the same one).</summary>
    Reassigned,

    /// <summary>Moved to a new appointment time.</summary>
    Rescheduled,

    /// <summary>Could not be re-planned automatically; needs an admin.</summary>
    Flagged,

    /// <summary>Capacity released because the booking was cancelled.</summary>
    Released,
}

/// <summary>Assignment and schedule history (who, when, which employee/time, why).</summary>
public sealed class BookingAssignmentChange
{
    private BookingAssignmentChange() { }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public AssignmentChangeKind Kind { get; private set; }

    public Guid? FromEmployeeId { get; private set; }

    public Guid? ToEmployeeId { get; private set; }

    public DateTimeOffset? FromStartsAt { get; private set; }

    public DateTimeOffset? ToStartsAt { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public ActorRole ActorRole { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset At { get; private set; }

    internal static BookingAssignmentChange Create(
        Guid bookingId,
        AssignmentChangeKind kind,
        Guid? fromEmployee,
        Guid? toEmployee,
        DateTimeOffset? fromStart,
        DateTimeOffset? toStart,
        BookingActor actor,
        string? reason,
        DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            BookingId = bookingId,
            Kind = kind,
            FromEmployeeId = fromEmployee,
            ToEmployeeId = toEmployee,
            FromStartsAt = fromStart,
            ToStartsAt = toStart,
            ActorUserId = actor.UserId,
            ActorRole = actor.Role,
            Reason = reason,
            At = now,
        };
}

/// <summary>
/// One vehicle, one package (+ extras), one location, one appointment, one assigned employee. Catalog, vehicle
/// and location data are snapshots so later edits never rewrite history.
/// </summary>
public sealed class Booking
{
    private readonly List<BookingStatusChange> _statusHistory = [];
    private readonly List<BookingAssignmentChange> _assignmentHistory = [];

    private Booking() { }

    public Guid Id { get; private set; }

    /// <summary>Short code customers and support use, e.g. "K7M2Q9XA".</summary>
    public string Reference { get; private set; } = null!;

    public Guid GroupId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid VehicleId { get; private set; }

    /// <summary>Copied out of <see cref="Vehicle"/> for searching.</summary>
    public string PlateNumber { get; private set; } = null!;

    public VehicleSnapshot Vehicle { get; private set; } = null!;

    public Guid ServiceAreaId { get; private set; }

    public LocalizedText ServiceAreaName { get; private set; } = null!;

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public LocationSnapshot Location { get; private set; } = null!;

    public Guid PackageId { get; private set; }

    public List<BookingLine> Lines { get; private set; } = [];

    /// <summary>Sum of the lines, before any discount.</summary>
    public decimal Subtotal { get; private set; }

    /// <summary>This booking's share of the checkout's coupon discount.</summary>
    public decimal DiscountAmount { get; private set; }

    public string? CouponCode { get; private set; }

    /// <summary>What the customer pays: <see cref="Subtotal"/> minus <see cref="DiscountAmount"/>.</summary>
    public decimal TotalPrice { get; private set; }

    public int DurationMinutes { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public BookingStatus Status { get; private set; }

    public PaymentStatus PaymentStatus { get; private set; }

    public Guid EmployeeId { get; private set; }

    /// <summary>The capacity held in Scheduling; null once released (cancelled).</summary>
    public Guid? ReservationId { get; private set; }

    /// <summary>Set when automatic re-planning failed (e.g. the employee became unavailable).</summary>
    public bool NeedsAttention { get; private set; }

    public string? AttentionReason { get; private set; }

    public string? CustomerNotes { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancellationReason { get; private set; }

    public DateTimeOffset? OnTheWayAt { get; private set; }

    public DateTimeOffset? ArrivedAt { get; private set; }

    public DateTimeOffset? ServiceStartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public ArrivalCheck? Arrival { get; private set; }

    /// <summary>PostgreSQL xmin; guards concurrent edits.</summary>
    public uint Version { get; private set; }

    public IReadOnlyList<BookingStatusChange> StatusHistory => _statusHistory;

    public IReadOnlyList<BookingAssignmentChange> AssignmentHistory => _assignmentHistory;

    public TimeRange Time => new(StartsAt, EndsAt);

    public bool IsActive => Status is not (BookingStatus.Completed or BookingStatus.Cancelled or BookingStatus.CustomerUnavailable);

    public static Booking Create(
        Guid id,
        Guid groupId,
        Guid customerId,
        VehicleSnapshot vehicle,
        (Guid Id, LocalizedText Name) serviceArea,
        double latitude,
        double longitude,
        LocationSnapshot location,
        Guid packageId,
        IReadOnlyList<BookingLine> lines,
        TimeRange time,
        Guid employeeId,
        Guid reservationId,
        string? customerNotes,
        BookingActor actor,
        DateTimeOffset now,
        decimal discount = 0,
        string? couponCode = null)
    {
        var subtotal = lines.Sum(l => l.Price);
        if (discount < 0 || discount > subtotal)
        {
            throw new ArgumentOutOfRangeException(nameof(discount), "The discount must be between 0 and the subtotal.");
        }

        var booking = new Booking
        {
            Id = id,
            Reference = BookingReference.New(),
            GroupId = groupId,
            CustomerId = customerId,
            VehicleId = vehicle.VehicleId,
            PlateNumber = vehicle.PlateNumber,
            Vehicle = vehicle,
            ServiceAreaId = serviceArea.Id,
            ServiceAreaName = serviceArea.Name,
            Latitude = latitude,
            Longitude = longitude,
            Location = location,
            PackageId = packageId,
            Lines = [.. lines],
            Subtotal = subtotal,
            DiscountAmount = discount,
            CouponCode = discount > 0 ? couponCode : null,
            TotalPrice = subtotal - discount,
            DurationMinutes = lines.Sum(l => l.DurationMinutes),
            StartsAt = time.Start,
            EndsAt = time.End,
            Status = BookingStatus.Confirmed,
            PaymentStatus = PaymentStatus.Unpaid,
            EmployeeId = employeeId,
            ReservationId = reservationId,
            CustomerNotes = customerNotes,
            CreatedByUserId = actor.UserId ?? customerId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        booking._statusHistory.Add(BookingStatusChange.Create(id, null, BookingStatus.Confirmed, actor, null, now));
        booking._assignmentHistory.Add(BookingAssignmentChange.Create(
            id, AssignmentChangeKind.Assigned, null, employeeId, null, time.Start, actor, null, now));
        return booking;
    }

    public void Cancel(BookingActor actor, string? reason, DateTimeOffset now)
    {
        var from = Status;
        Status = BookingStatus.Cancelled;
        CancelledAt = now;
        CancellationReason = reason;
        NeedsAttention = false;
        AttentionReason = null;
        UpdatedAt = now;
        _statusHistory.Add(BookingStatusChange.Create(Id, from, BookingStatus.Cancelled, actor, reason, now));
        if (ReservationId is not null)
        {
            _assignmentHistory.Add(BookingAssignmentChange.Create(
                Id, AssignmentChangeKind.Released, EmployeeId, null, StartsAt, null, actor, reason, now));
            ReservationId = null;
        }
    }

    /// <summary>New time (and possibly employee) after the old capacity was released and the new one reserved.</summary>
    public void Reschedule(TimeRange time, Guid employeeId, Guid reservationId, BookingActor actor, string? reason, DateTimeOffset now)
    {
        _assignmentHistory.Add(BookingAssignmentChange.Create(
            Id, AssignmentChangeKind.Rescheduled, EmployeeId, employeeId, StartsAt, time.Start, actor, reason, now));
        StartsAt = time.Start;
        EndsAt = time.End;
        EmployeeId = employeeId;
        ReservationId = reservationId;
        NeedsAttention = false;
        AttentionReason = null;
        UpdatedAt = now;
    }

    public void Reassign(Guid employeeId, Guid reservationId, BookingActor actor, string? reason, DateTimeOffset now)
    {
        _assignmentHistory.Add(BookingAssignmentChange.Create(
            Id, AssignmentChangeKind.Reassigned, EmployeeId, employeeId, StartsAt, StartsAt, actor, reason, now));
        EmployeeId = employeeId;
        ReservationId = reservationId;
        NeedsAttention = false;
        AttentionReason = null;
        UpdatedAt = now;
    }

    // ---- service workflow (employee) ----

    public void StartTrip(BookingActor actor, DateTimeOffset now)
    {
        ChangeStatus(BookingStatus.OnTheWay, actor, null, now);
        OnTheWayAt = now;
    }

    public void Arrive(ArrivalCheck check, BookingActor actor, DateTimeOffset now)
    {
        ChangeStatus(BookingStatus.Arrived, actor, check.OverrideReason, now);
        OnTheWayAt ??= now;
        ArrivedAt = now;
        Arrival = check;
    }

    public void StartService(BookingActor actor, DateTimeOffset now)
    {
        ChangeStatus(BookingStatus.ServiceStarted, actor, null, now);
        ServiceStartedAt = now;
    }

    public void Complete(BookingActor actor, DateTimeOffset now)
    {
        ChangeStatus(BookingStatus.Completed, actor, null, now);
        CompletedAt = now;
    }

    /// <summary>The employee arrived but could not reach the customer or vehicle.</summary>
    public void MarkCustomerUnavailable(BookingActor actor, string reason, DateTimeOffset now) =>
        ChangeStatus(BookingStatus.CustomerUnavailable, actor, reason, now);

    /// <summary>Set by the Payments module when cash is recorded or a payment is voided.</summary>
    public void SetPaymentStatus(PaymentStatus status, DateTimeOffset now)
    {
        PaymentStatus = status;
        UpdatedAt = now;
    }

    private void ChangeStatus(BookingStatus to, BookingActor actor, string? reason, DateTimeOffset now)
    {
        var from = Status;
        Status = to;
        UpdatedAt = now;
        _statusHistory.Add(BookingStatusChange.Create(Id, from, to, actor, reason, now));
    }

    /// <summary>Automatic re-planning failed; the current assignment stays until an admin resolves it.</summary>
    public void Flag(string reason, DateTimeOffset now)
    {
        NeedsAttention = true;
        AttentionReason = reason;
        UpdatedAt = now;
        _assignmentHistory.Add(BookingAssignmentChange.Create(
            Id, AssignmentChangeKind.Flagged, EmployeeId, null, StartsAt, null, BookingActor.System, reason, now));
    }
}

public static class BookingReference
{
    // No 0/O, 1/I/L: easy to read out over the phone.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public const int Length = 8;

    public static string New() => RandomNumberGenerator.GetString(Alphabet, Length);
}
