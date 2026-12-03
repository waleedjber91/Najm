namespace Najm.UnitTests;

public class BusinessTimeZoneTests
{
    [Fact]
    public void Amman_time_zone_is_resolvable_on_this_platform()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

        Assert.NotNull(zone);
    }
}
