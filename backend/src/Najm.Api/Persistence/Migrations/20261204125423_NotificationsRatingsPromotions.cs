using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Najm.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261204125423_NotificationsRatingsPromotions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "communications");

        migrationBuilder.EnsureSchema(
            name: "promotions");

        migrationBuilder.AddColumn<string>(
            name: "coupon_code",
            schema: "bookings",
            table: "bookings",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "discount_amount",
            schema: "bookings",
            table: "bookings",
            type: "numeric(10,3)",
            precision: 10,
            scale: 3,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "subtotal",
            schema: "bookings",
            table: "bookings",
            type: "numeric(10,3)",
            precision: 10,
            scale: 3,
            nullable: false,
            defaultValue: 0m);

        // Bookings made before coupons existed: subtotal = total, no discount.
        migrationBuilder.Sql("UPDATE bookings.bookings SET subtotal = total_price;");

        migrationBuilder.CreateTable(
            name: "contact_info",
            schema: "communications",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                whats_app = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                website = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address = table.Column<string>(type: "jsonb", nullable: true),
                working_hours = table.Column<string>(type: "jsonb", nullable: true),
                message = table.Column<string>(type: "jsonb", nullable: true),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_info", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "coupons",
            schema: "promotions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                description = table.Column<string>(type: "jsonb", nullable: true),
                discount_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                value = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                max_discount = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                min_subtotal = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                valid_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                max_redemptions = table.Column<int>(type: "integer", nullable: true),
                max_per_customer = table.Column<int>(type: "integer", nullable: true),
                first_booking_only = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_coupons", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "notification_settings",
            schema: "communications",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                first_reminder_minutes = table.Column<int>(type: "integer", nullable: false),
                second_reminder_minutes = table.Column<int>(type: "integer", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_settings", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "notification_templates",
            schema: "communications",
            columns: table => new
            {
                @event = table.Column<string>(name: "event", type: "character varying(50)", maxLength: 50, nullable: false),
                title = table.Column<string>(type: "jsonb", nullable: false),
                body = table.Column<string>(type: "jsonb", nullable: false),
                in_app = table.Column<bool>(type: "boolean", nullable: false),
                push = table.Column<bool>(type: "boolean", nullable: false),
                whats_app = table.Column<bool>(type: "boolean", nullable: false),
                sms = table.Column<bool>(type: "boolean", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_templates", x => x.@event);
            });

        migrationBuilder.CreateTable(
            name: "notifications",
            schema: "communications",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                audience = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                @event = table.Column<string>(name: "event", type: "character varying(50)", maxLength: 50, nullable: false),
                values = table.Column<string>(type: "jsonb", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: true),
                dedupe_key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                title = table.Column<string>(type: "jsonb", nullable: true),
                body = table.Column<string>(type: "jsonb", nullable: true),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                hidden_in_app = table.Column<bool>(type: "boolean", nullable: false),
                read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notifications", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "service_ratings",
            schema: "bookings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                score = table.Column<int>(type: "integer", nullable: false),
                comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_ratings", x => x.id);
                table.CheckConstraint("ck_service_ratings_score", "score BETWEEN 1 AND 5");
                table.ForeignKey(
                    name: "fk_service_ratings_bookings_booking_id",
                    column: x => x.booking_id,
                    principalSchema: "bookings",
                    principalTable: "bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_devices",
            schema: "communications",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                token = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                platform = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_devices", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "coupon_redemptions",
            schema: "promotions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                coupon_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                discount = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                redeemed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_coupon_redemptions", x => x.id);
                table.ForeignKey(
                    name: "fk_coupon_redemptions_coupons_coupon_id",
                    column: x => x.coupon_id,
                    principalSchema: "promotions",
                    principalTable: "coupons",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "notification_deliveries",
            schema: "communications",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                language = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                recipient = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                provider_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_deliveries", x => x.id);
                table.ForeignKey(
                    name: "fk_notification_deliveries_notifications_notification_id",
                    column: x => x.notification_id,
                    principalSchema: "communications",
                    principalTable: "notifications",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_coupon_redemptions_coupon_id_customer_id",
            schema: "promotions",
            table: "coupon_redemptions",
            columns: new[] { "coupon_id", "customer_id" });

        migrationBuilder.CreateIndex(
            name: "ix_coupon_redemptions_order_id",
            schema: "promotions",
            table: "coupon_redemptions",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_coupons_code",
            schema: "promotions",
            table: "coupons",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_notification_deliveries_created_at",
            schema: "communications",
            table: "notification_deliveries",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_notification_deliveries_notification_id",
            schema: "communications",
            table: "notification_deliveries",
            column: "notification_id");

        migrationBuilder.CreateIndex(
            name: "ix_notification_deliveries_pending",
            schema: "communications",
            table: "notification_deliveries",
            column: "next_attempt_at",
            filter: "status = 'Pending'");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_dedupe_key",
            schema: "communications",
            table: "notifications",
            column: "dedupe_key",
            unique: true,
            filter: "dedupe_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_unprocessed",
            schema: "communications",
            table: "notifications",
            column: "created_at",
            filter: "processed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_user_id_created_at",
            schema: "communications",
            table: "notifications",
            columns: new[] { "user_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_service_ratings_booking_id",
            schema: "bookings",
            table: "service_ratings",
            column: "booking_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_service_ratings_created_at",
            schema: "bookings",
            table: "service_ratings",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_service_ratings_employee_id_created_at",
            schema: "bookings",
            table: "service_ratings",
            columns: new[] { "employee_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_user_devices_token",
            schema: "communications",
            table: "user_devices",
            column: "token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_user_devices_user_id",
            schema: "communications",
            table: "user_devices",
            column: "user_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "contact_info",
            schema: "communications");

        migrationBuilder.DropTable(
            name: "coupon_redemptions",
            schema: "promotions");

        migrationBuilder.DropTable(
            name: "notification_deliveries",
            schema: "communications");

        migrationBuilder.DropTable(
            name: "notification_settings",
            schema: "communications");

        migrationBuilder.DropTable(
            name: "notification_templates",
            schema: "communications");

        migrationBuilder.DropTable(
            name: "service_ratings",
            schema: "bookings");

        migrationBuilder.DropTable(
            name: "user_devices",
            schema: "communications");

        migrationBuilder.DropTable(
            name: "coupons",
            schema: "promotions");

        migrationBuilder.DropTable(
            name: "notifications",
            schema: "communications");

        migrationBuilder.DropColumn(
            name: "coupon_code",
            schema: "bookings",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "discount_amount",
            schema: "bookings",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "subtotal",
            schema: "bookings",
            table: "bookings");
    }
}
