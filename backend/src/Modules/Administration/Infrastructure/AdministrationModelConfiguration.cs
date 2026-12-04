using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Administration.Domain;

namespace Najm.Modules.Administration.Infrastructure;

internal sealed class AdministrationModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "administration";

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditEvent>(e =>
        {
            e.ToTable("audit_events", Schema);
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Sequence).UseIdentityAlwaysColumn();
            e.HasIndex(x => x.Sequence);
            e.Property(x => x.ActorMobile).HasMaxLength(20);
            e.Property(x => x.Action).HasMaxLength(100);
            e.Property(x => x.EntityType).HasMaxLength(50);
            e.Property(x => x.EntityId).HasMaxLength(100);
            e.Property(x => x.Method).HasMaxLength(10);
            e.Property(x => x.Path).HasMaxLength(300);
            e.Property(x => x.Reason).HasMaxLength(AuditEvent.MaxReason);
            e.Property(x => x.Details).HasMaxLength(AuditEvent.MaxDetails);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasIndex(x => x.OccurredAt);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.HasIndex(x => x.ActorId);
        });

        modelBuilder.Entity<BrandingSettings>(b =>
        {
            b.ToTable("branding_settings", Schema);
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.AppNameEn).HasMaxLength(BrandingSettings.MaxName);
            b.Property(x => x.AppNameAr).HasMaxLength(BrandingSettings.MaxName);
            b.Property(x => x.PrimaryColor).HasMaxLength(7);
            b.Property(x => x.LogoUrl).HasMaxLength(BrandingSettings.MaxLogoUrl);
            b.Property(x => x.DefaultLanguage).HasMaxLength(2);
            b.Property(x => x.Version).IsRowVersion();
        });
    }
}
