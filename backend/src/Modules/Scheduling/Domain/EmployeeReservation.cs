using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Scheduling.Domain;

/// <summary>
/// Capacity held for one job: an employee, a service interval and the job location.
/// A database exclusion constraint guarantees active reservations of one employee never overlap.
/// </summary>
public sealed class EmployeeReservation
{
    private EmployeeReservation() { }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    /// <summary>The owning record (the booking, from Phase 4).</summary>
    public Guid? ReferenceId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReleasedAt { get; private set; }

    public TimeRange Time => new(StartsAt, EndsAt);

    public GeoLocation Location => new(Latitude, Longitude);

    public static EmployeeReservation Create(Guid employeeId, TimeRange time, GeoLocation location, Guid? referenceId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        EmployeeId = employeeId,
        StartsAt = time.Start,
        EndsAt = time.End,
        Latitude = location.Latitude,
        Longitude = location.Longitude,
        ReferenceId = referenceId,
        CreatedAt = now,
    };

    public void Release(DateTimeOffset now) => ReleasedAt ??= now;
}
