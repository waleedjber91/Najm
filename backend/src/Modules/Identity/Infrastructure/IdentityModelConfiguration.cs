using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Identity.Domain;

namespace Najm.Modules.Identity.Infrastructure;

internal sealed class IdentityModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "identity";

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("users", Schema);
            user.HasKey(u => u.Id);
            user.Property(u => u.MobileNumber).HasMaxLength(20);
            user.HasIndex(u => u.MobileNumber).IsUnique();
            user.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            user.Property(u => u.Status).HasConversion<string>().HasMaxLength(20);
            user.Ignore(u => u.RoleName);
        });

        modelBuilder.Entity<OtpChallenge>(otp =>
        {
            otp.ToTable("otp_challenges", Schema);
            otp.HasKey(c => c.Id);
            otp.Property(c => c.MobileNumber).HasMaxLength(20);
            otp.Property(c => c.ClientApp).HasConversion<string>().HasMaxLength(20);
            otp.Property(c => c.Purpose).HasMaxLength(30);
            otp.Property(c => c.Provider).HasMaxLength(30);
            otp.Property(c => c.ProviderReference).HasMaxLength(200);
            otp.Property(c => c.CodeHash).HasMaxLength(64);
            otp.Property(c => c.Version).IsRowVersion();
            otp.HasIndex(c => new { c.MobileNumber, c.CreatedAt });
        });

        modelBuilder.Entity<RefreshSession>(session =>
        {
            session.ToTable("refresh_sessions", Schema);
            session.HasKey(s => s.Id);
            session.Property(s => s.ClientApp).HasConversion<string>().HasMaxLength(20);
            session.Property(s => s.TokenHash).HasMaxLength(64);
            session.HasIndex(s => s.TokenHash).IsUnique();
            session.Property(s => s.RevokedReason).HasConversion<string>().HasMaxLength(30);
            session.Property(s => s.Version).IsRowVersion();
            session.HasIndex(s => s.UserId);
            session.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
