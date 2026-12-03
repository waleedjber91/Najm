using Najm.BuildingBlocks.Domain;

namespace Najm.UnitTests;

public class TimeRangeTests
{
    private static DateTimeOffset H(int hour) => new(2030, 1, 1, hour, 0, 0, TimeSpan.Zero);

    private static TimeRange R(int from, int to) => new(H(from), H(to));

    [Fact]
    public void Touching_ranges_do_not_overlap()
    {
        Assert.False(R(9, 10).Overlaps(R(10, 11)));
        Assert.True(R(9, 11).Overlaps(R(10, 12)));
    }

    [Fact]
    public void Subtract_splits_windows_around_holes()
    {
        var result = TimeRange.Subtract([R(8, 18)], [R(10, 11), R(14, 15)]);

        Assert.Equal([R(8, 10), R(11, 14), R(15, 18)], result);
    }

    [Fact]
    public void Subtract_handles_holes_covering_edges_and_whole_windows()
    {
        var result = TimeRange.Subtract([R(8, 12), R(13, 17)], [R(7, 9), R(13, 17)]);

        Assert.Equal([R(9, 12)], result);
    }
}
