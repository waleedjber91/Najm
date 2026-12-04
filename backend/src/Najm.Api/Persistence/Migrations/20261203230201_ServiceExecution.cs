using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Najm.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203230201_ServiceExecution : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "payments");

        migrationBuilder.AddColumn<string>(
            name: "arrival",
            schema: "bookings",
            table: "bookings",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "arrived_at",
            schema: "bookings",
            table: "bookings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "completed_at",
            schema: "bookings",
            table: "bookings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "on_the_way_at",
            schema: "bookings",
            table: "bookings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "service_started_at",
            schema: "bookings",
            table: "bookings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "booking_photos",
            schema: "bookings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                content_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                latitude = table.Column<double>(type: "double precision", nullable: true),
                longitude = table.Column<double>(type: "double precision", nullable: true),
                accuracy_meters = table.Column<double>(type: "double precision", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_booking_photos", x => x.id);
                table.ForeignKey(
                    name: "fk_booking_photos_bookings_booking_id",
                    column: x => x.booking_id,
                    principalSchema: "bookings",
                    principalTable: "bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "cash_payments",
            schema: "payments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_reference = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                collected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                recorded_by = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                receipt_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                voided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                voided_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                void_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_cash_payments", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "service_settings",
            schema: "bookings",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                arrival_radius_meters = table.Column<int>(type: "integer", nullable: false),
                max_gps_accuracy_meters = table.Column<int>(type: "integer", nullable: false),
                min_before_photos = table.Column<int>(type: "integer", nullable: false),
                min_after_photos = table.Column<int>(type: "integer", nullable: false),
                max_photos_per_kind = table.Column<int>(type: "integer", nullable: false),
                max_photo_size_mb = table.Column<int>(type: "integer", nullable: false),
                on_the_way_lead_minutes = table.Column<int>(type: "integer", nullable: false),
                contact_visible_before_minutes = table.Column<int>(type: "integer", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_settings", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "payment_adjustments",
            schema: "payments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payment_adjustments", x => x.id);
                table.ForeignKey(
                    name: "fk_payment_adjustments_cash_payments_payment_id",
                    column: x => x.payment_id,
                    principalSchema: "payments",
                    principalTable: "cash_payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "payment_receipts",
            schema: "payments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                receipt_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                snapshot = table.Column<string>(type: "jsonb", nullable: false),
                issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                voided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payment_receipts", x => x.id);
                table.ForeignKey(
                    name: "fk_payment_receipts_cash_payments_payment_id",
                    column: x => x.payment_id,
                    principalSchema: "payments",
                    principalTable: "cash_payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_booking_photos_booking_id_kind",
            schema: "bookings",
            table: "booking_photos",
            columns: new[] { "booking_id", "kind" });

        migrationBuilder.CreateIndex(
            name: "ix_cash_payments_collected_at",
            schema: "payments",
            table: "cash_payments",
            column: "collected_at");

        migrationBuilder.CreateIndex(
            name: "ix_cash_payments_employee_id_collected_at",
            schema: "payments",
            table: "cash_payments",
            columns: new[] { "employee_id", "collected_at" });

        migrationBuilder.CreateIndex(
            name: "ix_cash_payments_receipt_number",
            schema: "payments",
            table: "cash_payments",
            column: "receipt_number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_cash_payments_booking_confirmed",
            schema: "payments",
            table: "cash_payments",
            column: "booking_id",
            unique: true,
            filter: "status = 'Confirmed'");

        migrationBuilder.CreateIndex(
            name: "ux_cash_payments_recorded_by_idempotency_key",
            schema: "payments",
            table: "cash_payments",
            columns: new[] { "recorded_by_user_id", "idempotency_key" },
            unique: true,
            filter: "idempotency_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_payment_adjustments_payment_id",
            schema: "payments",
            table: "payment_adjustments",
            column: "payment_id");

        migrationBuilder.CreateIndex(
            name: "ix_payment_receipts_booking_id_customer_id",
            schema: "payments",
            table: "payment_receipts",
            columns: new[] { "booking_id", "customer_id" });

        migrationBuilder.CreateIndex(
            name: "ix_payment_receipts_payment_id",
            schema: "payments",
            table: "payment_receipts",
            column: "payment_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payment_receipts_receipt_number",
            schema: "payments",
            table: "payment_receipts",
            column: "receipt_number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "booking_photos",
            schema: "bookings");

        migrationBuilder.DropTable(
            name: "payment_adjustments",
            schema: "payments");

        migrationBuilder.DropTable(
            name: "payment_receipts",
            schema: "payments");

        migrationBuilder.DropTable(
            name: "service_settings",
            schema: "bookings");

        migrationBuilder.DropTable(
            name: "cash_payments",
            schema: "payments");

        migrationBuilder.DropColumn(
            name: "arrival",
            schema: "bookings",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "arrived_at",
            schema: "bookings",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "completed_at",
            schema: "bookings",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "on_the_way_at",
            schema: "bookings",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "service_started_at",
            schema: "bookings",
            table: "bookings");
    }
}
