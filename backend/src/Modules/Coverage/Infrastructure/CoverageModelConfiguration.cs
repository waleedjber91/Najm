using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Coverage.Domain;

namespace Najm.Modules.Coverage.Infrastructure;

internal sealed class CoverageModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "coverage";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ServiceArea>(area =>
        {
            area.ToTable("service_areas", Schema);
            area.HasKey(a => a.Id);
            area.Property(a => a.NameEn).HasMaxLength(100);
            area.Property(a => a.NameAr).HasMaxLength(100);
            area.Property(a => a.Boundary)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => JsonSerializer.Deserialize<List<GeoPoint>>(v, JsonOptions) ?? new List<GeoPoint>(),
                    new ValueComparer<List<GeoPoint>>(
                        (a, b) => (a ?? new List<GeoPoint>()).SequenceEqual(b ?? new List<GeoPoint>()),
                        v => v.Aggregate(0, (hash, p) => HashCode.Combine(hash, p.GetHashCode())),
                        v => v.ToList()));
        });
    }
}
