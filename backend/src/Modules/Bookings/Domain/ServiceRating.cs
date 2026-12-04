namespace Najm.Modules.Bookings.Domain;

/// <summary>The customer's 1–5 star rating of a completed booking (one per booking).</summary>
public sealed class ServiceRating
{
    public const int MaxCommentLength = 500;

    /// <summary>How long after completion the customer may rate.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromDays(30);

    private ServiceRating() { }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public Guid CustomerId { get; private set; }

    /// <summary>The employee who did the job (copied for reporting).</summary>
    public Guid EmployeeId { get; private set; }

    public int Score { get; private set; }

    public string? Comment { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static ServiceRating Create(Booking booking, int score, string? comment, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        BookingId = booking.Id,
        CustomerId = booking.CustomerId,
        EmployeeId = booking.EmployeeId,
        Score = score,
        Comment = comment,
        CreatedAt = now,
    };
}
