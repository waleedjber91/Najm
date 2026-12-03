using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Najm.Api.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203211800_CatalogCoverageAndCustomerAssets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "catalog");

        migrationBuilder.EnsureSchema(
            name: "coverage");

        migrationBuilder.CreateTable(
            name: "customer_addresses",
            schema: "customers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                label = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                latitude = table.Column<double>(type: "double precision", nullable: false),
                longitude = table.Column<double>(type: "double precision", nullable: false),
                street = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                building_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                floor = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                apartment = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                landmark = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                access_instructions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                gate_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                parking_details = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                is_default = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_customer_addresses", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "customer_vehicles",
            schema: "customers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                vehicle_category_id = table.Column<Guid>(type: "uuid", nullable: false),
                make_id = table.Column<Guid>(type: "uuid", nullable: false),
                model_id = table.Column<Guid>(type: "uuid", nullable: false),
                color_id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                plate_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                is_default = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_customer_vehicles", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "service_areas",
            schema: "coverage",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                boundary = table.Column<string>(type: "jsonb", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_areas", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "service_categories",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_categories", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "service_extras",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                description_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                description_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_extras", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "vehicle_categories",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vehicle_categories", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "vehicle_colors",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vehicle_colors", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "vehicle_makes",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vehicle_makes", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "service_packages",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                category_id = table.Column<Guid>(type: "uuid", nullable: false),
                image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                features = table.Column<string>(type: "jsonb", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                description_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                description_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_packages", x => x.id);
                table.ForeignKey(
                    name: "fk_service_packages_service_categories_category_id",
                    column: x => x.category_id,
                    principalSchema: "catalog",
                    principalTable: "service_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "extra_prices",
            schema: "catalog",
            columns: table => new
            {
                vehicle_category_id = table.Column<Guid>(type: "uuid", nullable: false),
                extra_id = table.Column<Guid>(type: "uuid", nullable: false),
                price = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_extra_prices", x => new { x.extra_id, x.vehicle_category_id });
                table.ForeignKey(
                    name: "fk_extra_prices_service_extras_extra_id",
                    column: x => x.extra_id,
                    principalSchema: "catalog",
                    principalTable: "service_extras",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_extra_prices_vehicle_categories_vehicle_category_id",
                    column: x => x.vehicle_category_id,
                    principalSchema: "catalog",
                    principalTable: "vehicle_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "vehicle_models",
            schema: "catalog",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                make_id = table.Column<Guid>(type: "uuid", nullable: false),
                name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vehicle_models", x => x.id);
                table.ForeignKey(
                    name: "fk_vehicle_models_vehicle_makes_make_id",
                    column: x => x.make_id,
                    principalSchema: "catalog",
                    principalTable: "vehicle_makes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "package_prices",
            schema: "catalog",
            columns: table => new
            {
                vehicle_category_id = table.Column<Guid>(type: "uuid", nullable: false),
                package_id = table.Column<Guid>(type: "uuid", nullable: false),
                price = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_package_prices", x => new { x.package_id, x.vehicle_category_id });
                table.ForeignKey(
                    name: "fk_package_prices_service_packages_package_id",
                    column: x => x.package_id,
                    principalSchema: "catalog",
                    principalTable: "service_packages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_package_prices_vehicle_categories_vehicle_category_id",
                    column: x => x.vehicle_category_id,
                    principalSchema: "catalog",
                    principalTable: "vehicle_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_customer_addresses_customer_id",
            schema: "customers",
            table: "customer_addresses",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ux_customer_addresses_default",
            schema: "customers",
            table: "customer_addresses",
            column: "customer_id",
            unique: true,
            filter: "is_default AND removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_customer_vehicles_customer_id_plate_number",
            schema: "customers",
            table: "customer_vehicles",
            columns: new[] { "customer_id", "plate_number" },
            unique: true,
            filter: "removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_customer_vehicles_default",
            schema: "customers",
            table: "customer_vehicles",
            column: "customer_id",
            unique: true,
            filter: "is_default AND removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_extra_prices_vehicle_category_id",
            schema: "catalog",
            table: "extra_prices",
            column: "vehicle_category_id");

        migrationBuilder.CreateIndex(
            name: "ix_package_prices_vehicle_category_id",
            schema: "catalog",
            table: "package_prices",
            column: "vehicle_category_id");

        migrationBuilder.CreateIndex(
            name: "ix_service_packages_category_id",
            schema: "catalog",
            table: "service_packages",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_vehicle_models_make_id",
            schema: "catalog",
            table: "vehicle_models",
            column: "make_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "customer_addresses",
            schema: "customers");

        migrationBuilder.DropTable(
            name: "customer_vehicles",
            schema: "customers");

        migrationBuilder.DropTable(
            name: "extra_prices",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "package_prices",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "service_areas",
            schema: "coverage");

        migrationBuilder.DropTable(
            name: "vehicle_colors",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "vehicle_models",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "service_extras",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "service_packages",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "vehicle_categories",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "vehicle_makes",
            schema: "catalog");

        migrationBuilder.DropTable(
            name: "service_categories",
            schema: "catalog");
    }
}
