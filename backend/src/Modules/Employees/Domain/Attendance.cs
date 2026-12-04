namespace Najm.Modules.Employees.Domain;

public enum AttendanceStatus
{
    Present,
    Late,
    Absent,

    /// <summary>Approved absence (sick leave, emergency, …).</summary>
    Excused,
}

/// <summary>
/// What actually happened on one shift, recorded by an admin (employees do not clock in or out).
/// Later changes are adjustments and carry a reason; every change is also in the audit log.
/// </summary>
public sealed class AttendanceRecord
{
    public const int MaxNotes = 500;
    public const int MaxReason = 200;

    /// <summary>Actual times may differ from the shift by at most this much.</summary>
    public static readonly TimeSpan MaxDeviation = TimeSpan.FromHours(6);

    private AttendanceRecord()
    {
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid ShiftId { get; private set; }

    public AttendanceStatus Status { get; private set; }

    public DateTimeOffset? ActualStart { get; private set; }

    public DateTimeOffset? ActualEnd { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Why the latest adjustment was made (null for the first recording).</summary>
    public string? AdjustmentReason { get; private set; }

    public int Adjustments { get; private set; }

    public Guid RecordedBy { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public uint Version { get; private set; }

    public static AttendanceRecord Create(EmployeeShift shift, AttendanceValues values, Guid actor, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        EmployeeId = shift.EmployeeId,
        ShiftId = shift.Id,
        Status = values.Status,
        ActualStart = values.ActualStart,
        ActualEnd = values.ActualEnd,
        Notes = values.Notes,
        RecordedBy = actor,
        UpdatedBy = actor,
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void Adjust(AttendanceValues values, string reason, Guid actor, DateTimeOffset now)
    {
        Status = values.Status;
        ActualStart = values.ActualStart;
        ActualEnd = values.ActualEnd;
        Notes = values.Notes;
        AdjustmentReason = reason;
        Adjustments++;
        UpdatedBy = actor;
        UpdatedAt = now;
    }

    /// <summary>Checks the values against the shift; null when valid.</summary>
    public static string? Problem(EmployeeShift shift, AttendanceValues values, DateTimeOffset now)
    {
        var worked = values.Status is AttendanceStatus.Present or AttendanceStatus.Late;
        if (!worked && (values.ActualStart is not null || values.ActualEnd is not null))
        {
            return "times_for_absence";
        }

        if (values.Status != AttendanceStatus.Excused && now < shift.StartsAt)
        {
            return "not_started";
        }

        if (values.ActualStart is { } start && (start < shift.StartsAt - MaxDeviation || start > shift.EndsAt + MaxDeviation || start > now))
        {
            return "times_invalid";
        }

        if (values.ActualEnd is { } end &&
            (end < shift.StartsAt - MaxDeviation || end > shift.EndsAt + MaxDeviation || end > now ||
             (values.ActualStart is { } s && end <= s)))
        {
            return "times_invalid";
        }

        return values.Notes?.Length > MaxNotes ? "notes_invalid" : null;
    }
}

public sealed record AttendanceValues(AttendanceStatus Status, DateTimeOffset? ActualStart, DateTimeOffset? ActualEnd, string? Notes);
