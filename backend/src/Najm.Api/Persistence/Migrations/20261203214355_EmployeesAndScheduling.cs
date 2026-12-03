using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Najm.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203214355_EmployeesAndScheduling : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "scheduling");

        migrationBuilder.EnsureSchema(
            name: "employees");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

        migrationBuilder.CreateTable(
            name: "business_closures",
            schema: "scheduling",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: false),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_business_closures", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "employee_reservations",
            schema: "scheduling",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                latitude = table.Column<double>(type: "double precision", nullable: false),
                longitude = table.Column<double>(type: "double precision", nullable: false),
                reference_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_reservations", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "employees",
            schema: "employees",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                full_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                mobile_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employees", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "scheduling_settings",
            schema: "scheduling",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                weekly_hours = table.Column<string>(type: "jsonb", nullable: false),
                slot_interval_minutes = table.Column<int>(type: "integer", nullable: false),
                minimum_lead_time_minutes = table.Column<int>(type: "integer", nullable: false),
                booking_horizon_days = table.Column<int>(type: "integer", nullable: false),
                buffer_minutes = table.Column<int>(type: "integer", nullable: false),
                average_speed_kmh = table.Column<double>(type: "double precision", nullable: false),
                road_distance_factor = table.Column<double>(type: "double precision", nullable: false),
                minimum_travel_minutes = table.Column<int>(type: "integer", nullable: false),
                maximum_travel_minutes = table.Column<int>(type: "integer", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_scheduling_settings", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "employee_shifts",
            schema: "employees",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_shifts", x => x.id);
                table.ForeignKey(
                    name: "fk_employee_shifts_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "employees",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "employee_unavailability",
            schema: "employees",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_unavailability", x => x.id);
                table.ForeignKey(
                    name: "fk_employee_unavailability_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "employees",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_business_closures_start_date_end_date",
            schema: "scheduling",
            table: "business_closures",
            columns: new[] { "start_date", "end_date" });

        migrationBuilder.CreateIndex(
            name: "ix_employee_reservations_employee_id_starts_at",
            schema: "scheduling",
            table: "employee_reservations",
            columns: new[] { "employee_id", "starts_at" });

        migrationBuilder.CreateIndex(
            name: "ix_employee_reservations_reference_id",
            schema: "scheduling",
            table: "employee_reservations",
            column: "reference_id");

        migrationBuilder.CreateIndex(
            name: "ix_employee_shifts_employee_id_starts_at",
            schema: "employees",
            table: "employee_shifts",
            columns: new[] { "employee_id", "starts_at" });

        migrationBuilder.CreateIndex(
            name: "ix_employee_unavailability_employee_id_starts_at",
            schema: "employees",
            table: "employee_unavailability",
            columns: new[] { "employee_id", "starts_at" });

        migrationBuilder.CreateIndex(
            name: "ix_employees_employee_code",
            schema: "employees",
            table: "employees",
            column: "employee_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_employees_user_id",
            schema: "employees",
            table: "employees",
            column: "user_id",
            unique: true);

        // Hand-written: active reservations of one employee may never overlap (safety net behind the
        // application-level lock). EF Core cannot express exclusion constraints.
        migrationBuilder.Sql("""
            ALTER TABLE scheduling.employee_reservations
            ADD CONSTRAINT ex_employee_reservations_no_overlap
            EXCLUDE USING gist (employee_id WITH =, tstzrange(starts_at, ends_at, '[)') WITH &&)
            WHERE (released_at IS NULL);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "business_closures",
            schema: "scheduling");

        migrationBuilder.DropTable(
            name: "employee_reservations",
            schema: "scheduling");

        migrationBuilder.DropTable(
            name: "employee_shifts",
            schema: "employees");

        migrationBuilder.DropTable(
            name: "employee_unavailability",
            schema: "employees");

        migrationBuilder.DropTable(
            name: "scheduling_settings",
            schema: "scheduling");

        migrationBuilder.DropTable(
            name: "employees",
            schema: "employees");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
    }
}
