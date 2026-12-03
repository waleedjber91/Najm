using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Najm.BuildingBlocks.Infrastructure.Persistence;

public static class PersistenceExtensions
{
    public const string ConnectionStringName = "Najm";

    /// <summary>Assembly that holds EF Core migrations (the API host).</summary>
    public const string MigrationsAssembly = "Najm.Api";

    public static IHostApplicationBuilder AddNajmPersistence(this IHostApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string 'ConnectionStrings:{ConnectionStringName}' is not configured.");
        }

        builder.Services.AddDbContext<NajmDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(MigrationsAssembly))
            .UseSnakeCaseNamingConvention());

        return builder;
    }
}
