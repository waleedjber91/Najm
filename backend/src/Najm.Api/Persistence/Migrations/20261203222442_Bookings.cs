using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Najm.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203222442_Bookings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "bookings");

        migrationBuilder.AddColumn<int>(
            name: "customer_change_cutoff_minutes",
            schema: "scheduling",
            table: "scheduling_settings",
            type: "integer",
            nullable: false,
            // Hand-edited: the existing settings row gets the 2-hour customer cutoff, not 0.
            defaultValue: 120);

        migrationBuilder.CreateTable(
            name: "booking_groups",
            schema: "bookings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_booking_groups", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "bookings",
            schema: "bookings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                reference = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                group_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                plate_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                vehicle = table.Column<string>(type: "jsonb", nullable: false),
                service_area_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_area_name = table.Column<string>(type: "jsonb", nullable: false),
                latitude = table.Column<double>(type: "double precision", nullable: false),
                longitude = table.Column<double>(type: "double precision", nullable: false),
                location = table.Column<string>(type: "jsonb", nullable: false),
                package_id = table.Column<Guid>(type: "uuid", nullable: false),
                lines = table.Column<string>(type: "jsonb", nullable: false),
                total_price = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                payment_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                reservation_id = table.Column<Guid>(type: "uuid", nullable: true),
                needs_attention = table.Column<bool>(type: "boolean", nullable: false),
                attention_reason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                customer_notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancellation_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bookings", x => x.id);
                table.ForeignKey(
                    name: "fk_bookings_booking_groups_group_id",
                    column: x => x.group_id,
                    principalSchema: "bookings",
                    principalTable: "booking_groups",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "booking_assignment_history",
            schema: "bookings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                from_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                to_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                from_starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                to_starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_booking_assignment_history", x => x.id);
                table.ForeignKey(
                    name: "fk_booking_assignment_history_bookings_booking_id",
                    column: x => x.booking_id,
                    principalSchema: "bookings",
                    principalTable: "bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "booking_status_history",
            schema: "bookings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                to_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_booking_status_history", x => x.id);
                table.ForeignKey(
                    name: "fk_booking_status_history_bookings_booking_id",
                    column: x => x.booking_id,
                    principalSchema: "bookings",
                    principalTable: "bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_booking_assignment_history_booking_id",
            schema: "bookings",
            table: "booking_assignment_history",
            column: "booking_id");

        migrationBuilder.CreateIndex(
            name: "ux_booking_groups_customer_idempotency_key",
            schema: "bookings",
            table: "booking_groups",
            columns: new[] { "customer_id", "idempotency_key" },
            unique: true,
            filter: "idempotency_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_booking_status_history_booking_id",
            schema: "bookings",
            table: "booking_status_history",
            column: "booking_id");

        migrationBuilder.CreateIndex(
            name: "ix_bookings_customer_id_starts_at",
            schema: "bookings",
            table: "bookings",
            columns: new[] { "customer_id", "starts_at" });

        migrationBuilder.CreateIndex(
            name: "ix_bookings_employee_id_starts_at",
            schema: "bookings",
            table: "bookings",
            columns: new[] { "employee_id", "starts_at" });

        migrationBuilder.CreateIndex(
            name: "ix_bookings_group_id",
            schema: "bookings",
            table: "bookings",
            column: "group_id");

        migrationBuilder.CreateIndex(
            name: "ix_bookings_needs_attention",
            schema: "bookings",
            table: "bookings",
            column: "needs_attention",
            filter: "needs_attention");

        migrationBuilder.CreateIndex(
            name: "ix_bookings_reference",
            schema: "bookings",
            table: "bookings",
            column: "reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_bookings_starts_at",
            schema: "bookings",
            table: "bookings",
            column: "starts_at");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "booking_assignment_history",
            schema: "bookings");

        migrationBuilder.DropTable(
            name: "booking_status_history",
            schema: "bookings");

        migrationBuilder.DropTable(
            name: "bookings",
            schema: "bookings");

        migrationBuilder.DropTable(
            name: "booking_groups",
            schema: "bookings");

        migrationBuilder.DropColumn(
            name: "customer_change_cutoff_minutes",
            schema: "scheduling",
            table: "scheduling_settings");
    }
}
