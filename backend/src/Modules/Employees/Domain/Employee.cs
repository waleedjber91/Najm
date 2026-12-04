using Najm.BuildingBlocks.Domain;

namespace Najm.Modules.Employees.Domain;

/// <summary>A company-employed washer. Linked 1:1 to an Identity user with the Employee role.</summary>
public sealed class Employee
{
    private Employee() { }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>Short staff code (e.g. "W-014"), upper case, unique.</summary>
    public string EmployeeCode { get; private set; } = null!;

    public string FullName { get; private set; } = null!;

    /// <summary>Copy of the sign-in mobile for display; the Identity user is the source of truth.</summary>
    public string MobileNumber { get; private set; } = null!;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Employee Create(Guid userId, string mobileNumber, string employeeCode, string fullName, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        UserId = userId,
        MobileNumber = mobileNumber,
        EmployeeCode = employeeCode,
        FullName = fullName,
        IsActive = true,
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void Update(string employeeCode, string fullName, bool isActive, DateTimeOffset now)
    {
        EmployeeCode = employeeCode;
        FullName = fullName;
        IsActive = isActive;
        UpdatedAt = now;
    }
}

/// <summary>A working period created individually by an admin (no recurring templates in the MVP).</summary>
public sealed class EmployeeShift
{
    private EmployeeShift() { }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public TimeRange Time => new(StartsAt, EndsAt);

    public static EmployeeShift Create(Guid employeeId, TimeRange time, string? notes, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        EmployeeId = employeeId,
        StartsAt = time.Start,
        EndsAt = time.End,
        Notes = notes,
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void Update(TimeRange time, string? notes, DateTimeOffset now)
    {
        StartsAt = time.Start;
        EndsAt = time.End;
        Notes = notes;
        UpdatedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        CancelledAt = now;
        UpdatedAt = now;
    }
}

/// <summary>A period an employee cannot work (sick leave, vacation, …), set by an admin.</summary>
public sealed class EmployeeUnavailability
{
    private EmployeeUnavailability() { }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public string Reason { get; private set; } = null!;

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    public TimeRange Time => new(StartsAt, EndsAt);

    public static EmployeeUnavailability Create(Guid employeeId, TimeRange time, string reason, Guid createdBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        EmployeeId = employeeId,
        StartsAt = time.Start,
        EndsAt = time.End,
        Reason = reason,
        CreatedByUserId = createdBy,
        CreatedAt = now,
    };

    public void Remove(DateTimeOffset now) => RemovedAt = now;
}
