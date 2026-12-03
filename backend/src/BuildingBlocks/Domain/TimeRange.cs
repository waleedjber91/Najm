namespace Najm.BuildingBlocks.Domain;

/// <summary>A half-open time interval [Start, End).</summary>
public readonly record struct TimeRange(DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;

    public bool Overlaps(TimeRange other) => Start < other.End && other.Start < End;

    public bool Contains(TimeRange other) => Start <= other.Start && other.End <= End;

    /// <summary>The parts of <paramref name="windows"/> not covered by any of <paramref name="holes"/>, in start order.</summary>
    public static List<TimeRange> Subtract(IEnumerable<TimeRange> windows, IReadOnlyCollection<TimeRange> holes)
    {
        var result = new List<TimeRange>();
        foreach (var window in windows)
        {
            var pieces = new List<TimeRange> { window };
            foreach (var hole in holes)
            {
                var next = new List<TimeRange>();
                foreach (var piece in pieces)
                {
                    if (!piece.Overlaps(hole))
                    {
                        next.Add(piece);
                        continue;
                    }

                    if (piece.Start < hole.Start)
                    {
                        next.Add(new TimeRange(piece.Start, hole.Start));
                    }

                    if (hole.End < piece.End)
                    {
                        next.Add(new TimeRange(hole.End, piece.End));
                    }
                }

                pieces = next;
            }

            result.AddRange(pieces);
        }

        result.Sort((a, b) => a.Start.CompareTo(b.Start));
        return result;
    }
}
