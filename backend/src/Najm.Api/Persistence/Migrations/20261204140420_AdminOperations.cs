using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Najm.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261204140420_AdminOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "administration");

        migrationBuilder.CreateTable(
            name: "attendance_records",
            schema: "employees",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                actual_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                actual_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                adjustment_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                adjustments = table.Column<int>(type: "integer", nullable: false),
                recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_attendance_records", x => x.id);
                table.ForeignKey(
                    name: "fk_attendance_records_employee_shifts_shift_id",
                    column: x => x.shift_id,
                    principalSchema: "employees",
                    principalTable: "employee_shifts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_attendance_records_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "employees",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "audit_events",
            schema: "administration",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                sequence = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_mobile = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                entity_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                status_code = table.Column<int>(type: "integer", nullable: false),
                reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                details = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_events", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "branding_settings",
            schema: "administration",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                app_name_en = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                app_name_ar = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                primary_color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                logo_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                default_language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_branding_settings", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_attendance_records_employee_id",
            schema: "employees",
            table: "attendance_records",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_attendance_records_shift_id",
            schema: "employees",
            table: "attendance_records",
            column: "shift_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_audit_events_actor_id",
            schema: "administration",
            table: "audit_events",
            column: "actor_id");

        migrationBuilder.CreateIndex(
            name: "ix_audit_events_entity_type_entity_id",
            schema: "administration",
            table: "audit_events",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_events_occurred_at",
            schema: "administration",
            table: "audit_events",
            column: "occurred_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_events_sequence",
            schema: "administration",
            table: "audit_events",
            column: "sequence");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "attendance_records",
            schema: "employees");

        migrationBuilder.DropTable(
            name: "audit_events",
            schema: "administration");

        migrationBuilder.DropTable(
            name: "branding_settings",
            schema: "administration");
    }
}
