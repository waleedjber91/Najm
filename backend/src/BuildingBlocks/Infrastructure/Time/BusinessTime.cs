using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Najm.BuildingBlocks.Infrastructure.Time;

/// <summary>
/// The business time zone (<c>Business:TimeZone</c>, default Asia/Amman). Store UTC; use this for business
/// rules (operating hours, "today") and for showing times to users.
/// </summary>
public sealed class BusinessTime(TimeZoneInfo zone)
{
    public TimeZoneInfo Zone { get; } = zone;

    public string ZoneId => Zone.Id;

    public DateTimeOffset ToLocal(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Zone);

    public DateOnly LocalDate(DateTimeOffset value) => DateOnly.FromDateTime(ToLocal(value).DateTime);

    /// <summary>The UTC instant of a local wall-clock time on a business date.</summary>
    public DateTimeOffset ToUtc(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Zone), TimeSpan.Zero);
    }

    public static IHostApplicationBuilder AddBusinessTime(IHostApplicationBuilder builder)
    {
        var zoneId = builder.Configuration["Business:TimeZone"] ?? "Asia/Amman";
        builder.Services.AddSingleton(new BusinessTime(TimeZoneInfo.FindSystemTimeZoneById(zoneId)));
        return builder;
    }
}
