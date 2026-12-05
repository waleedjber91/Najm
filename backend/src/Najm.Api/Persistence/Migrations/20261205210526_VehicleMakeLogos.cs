using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Najm.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205210526_VehicleMakeLogos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "logo_key",
            schema: "catalog",
            table: "vehicle_makes",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        // Bookings now keep the car's make id (for its logo). Fill it in for existing bookings from the
        // customer's car; a car whose make was changed after booking gets its current make.
        migrationBuilder.Sql("""
            UPDATE bookings.bookings AS b
            SET vehicle = b.vehicle || jsonb_build_object('makeId', v.make_id)
            FROM customers.customer_vehicles AS v
            WHERE v.id = (b.vehicle ->> 'vehicleId')::uuid AND NOT (b.vehicle ? 'makeId');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE bookings.bookings SET vehicle = vehicle - 'makeId';");

        migrationBuilder.DropColumn(
            name: "logo_key",
            schema: "catalog",
            table: "vehicle_makes");
    }
}
