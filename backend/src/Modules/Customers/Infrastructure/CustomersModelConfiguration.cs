using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Customers.Domain;

namespace Najm.Modules.Customers.Infrastructure;

internal sealed class CustomersModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "customers";

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomerProfile>(profile =>
        {
            profile.ToTable("customer_profiles", Schema);
            profile.HasKey(p => p.UserId);
            profile.Property(p => p.UserId).ValueGeneratedNever();
            profile.Property(p => p.FullName).HasMaxLength(100);
            profile.Property(p => p.Email).HasMaxLength(254);
            profile.Property(p => p.PreferredLanguage).HasMaxLength(5);
        });
    }
}
