namespace Najm.BuildingBlocks.Domain;

/// <summary>An inclusive range of business dates for reports, histories and exports.</summary>
public readonly record struct DateRange(DateOnly From, DateOnly To)
{
    /// <summary>Longest range a report or export may cover (about three months).</summary>
    public const int MaxDays = 93;

    public static readonly Error Invalid = new(
        "common.date_range_invalid", ErrorType.Validation,
        new($"Choose a date range of at most {MaxDays} days, with the start on or before the end.",
            $"اختر فترة لا تزيد عن {MaxDays} يوماً، تبدأ قبل نهايتها أو في نفس اليوم."));

    public int Days => To.DayNumber - From.DayNumber + 1;

    /// <summary>Fills missing ends (<paramref name="from"/> alone means that one day; nothing means today) and checks the length.</summary>
    public static Result<DateRange> Create(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var range = new DateRange(from ?? to ?? today, to ?? from ?? today);
        return range.Days is < 1 or > MaxDays ? Invalid : range;
    }
}
