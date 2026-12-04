using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Communications.Domain;

namespace Najm.Modules.Communications.Infrastructure;

internal sealed class CommunicationsModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "communications";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Notification>(n =>
        {
            n.ToTable("notifications", Schema);
            n.HasKey(x => x.Id);
            n.Property(x => x.Id).ValueGeneratedNever();
            n.Property(x => x.Audience).HasConversion<string>().HasMaxLength(20);
            n.Property(x => x.Event).HasMaxLength(50);
            n.Property(x => x.DedupeKey).HasMaxLength(150);
            n.Property(x => x.Values).HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<Dictionary<string, LocalizedText>>(v, JsonOptions) ?? new Dictionary<string, LocalizedText>(),
                new ValueComparer<Dictionary<string, LocalizedText>>(
                    (a, b) => JsonSerializer.Serialize(a, JsonOptions) == JsonSerializer.Serialize(b, JsonOptions),
                    v => JsonSerializer.Serialize(v, JsonOptions).GetHashCode(StringComparison.Ordinal),
                    v => new Dictionary<string, LocalizedText>(v)));
            OptionalJson(n.Property(x => x.Title));
            OptionalJson(n.Property(x => x.Body));
            n.HasIndex(x => new { x.UserId, x.CreatedAt });
            n.HasIndex(x => x.CreatedAt).HasFilter("processed_at IS NULL").HasDatabaseName("ix_notifications_unprocessed");
            n.HasIndex(x => x.DedupeKey).IsUnique().HasFilter("dedupe_key IS NOT NULL");
        });

        modelBuilder.Entity<NotificationDelivery>(d =>
        {
            d.ToTable("notification_deliveries", Schema);
            d.HasKey(x => x.Id);
            d.Property(x => x.Id).ValueGeneratedNever();
            d.Property(x => x.Channel).HasConversion<string>().HasMaxLength(20);
            d.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            d.Property(x => x.Language).HasMaxLength(5);
            d.Property(x => x.Recipient).HasMaxLength(50);
            d.Property(x => x.ProviderReference).HasMaxLength(200);
            d.Property(x => x.LastError).HasMaxLength(500);
            d.Property(x => x.Version).IsRowVersion();
            d.HasOne<Notification>().WithMany().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
            d.HasIndex(x => x.NextAttemptAt).HasFilter("status = 'Pending'").HasDatabaseName("ix_notification_deliveries_pending");
            d.HasIndex(x => x.CreatedAt);
        });

        modelBuilder.Entity<NotificationTemplate>(t =>
        {
            t.ToTable("notification_templates", Schema);
            t.HasKey(x => x.Event);
            t.Property(x => x.Event).HasMaxLength(50);
            Json(t.Property(x => x.Title));
            Json(t.Property(x => x.Body));
        });

        modelBuilder.Entity<UserDevice>(d =>
        {
            d.ToTable("user_devices", Schema);
            d.HasKey(x => x.Id);
            d.Property(x => x.Id).ValueGeneratedNever();
            d.Property(x => x.Token).HasMaxLength(500);
            d.Property(x => x.Platform).HasMaxLength(20);
            d.HasIndex(x => x.Token).IsUnique();
            d.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<NotificationSettings>(s =>
        {
            s.ToTable("notification_settings", Schema);
            s.HasKey(x => x.Id);
            s.Property(x => x.Id).ValueGeneratedNever();
            s.Ignore(x => x.Offsets);
        });

        modelBuilder.Entity<ContactInfo>(c =>
        {
            c.ToTable("contact_info", Schema);
            c.HasKey(x => x.Id);
            c.Property(x => x.Id).ValueGeneratedNever();
            c.Property(x => x.WhatsApp).HasMaxLength(20);
            c.Property(x => x.Phone).HasMaxLength(20);
            c.Property(x => x.Email).HasMaxLength(200);
            c.Property(x => x.Website).HasMaxLength(300);
            OptionalJson(c.Property(x => x.Address));
            OptionalJson(c.Property(x => x.WorkingHours));
            OptionalJson(c.Property(x => x.Message));
        });
    }

    private static void Json(PropertyBuilder<LocalizedText> property) =>
        property.HasColumnType("jsonb").HasConversion(
            v => JsonSerializer.Serialize(v, JsonOptions),
            v => JsonSerializer.Deserialize<LocalizedText>(v, JsonOptions)!,
            new ValueComparer<LocalizedText>((a, b) => Equals(a, b), v => v.GetHashCode(), v => v));

    private static void OptionalJson(PropertyBuilder<LocalizedText?> property) =>
        property.HasColumnType("jsonb").HasConversion(
            v => v == null ? null : JsonSerializer.Serialize(v, JsonOptions),
            v => v == null ? null : JsonSerializer.Deserialize<LocalizedText>(v, JsonOptions),
            new ValueComparer<LocalizedText?>((a, b) => Equals(a, b), v => v == null ? 0 : v.GetHashCode(), v => v));
}
