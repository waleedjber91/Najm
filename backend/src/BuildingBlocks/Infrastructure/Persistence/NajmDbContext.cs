using Microsoft.EntityFrameworkCore;

namespace Najm.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Lets each module own the mapping of its entities (in its own PostgreSQL schema)
/// while all modules share one database, one migration history and one transaction scope.
/// </summary>
public interface IModuleModelConfiguration
{
    void Configure(ModelBuilder modelBuilder);
}

/// <summary>Single EF Core context for the modular monolith. Modules contribute mappings via
/// <see cref="IModuleModelConfiguration"/>; do not add module DbSets here.</summary>
public sealed class NajmDbContext(
    DbContextOptions<NajmDbContext> options,
    IEnumerable<IModuleModelConfiguration> moduleConfigurations) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        foreach (var configuration in moduleConfigurations)
        {
            configuration.Configure(modelBuilder);
        }
    }
}
