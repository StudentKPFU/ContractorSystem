using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCoverageAreaProjections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "coverage_area_category_projection",
                columns: table => new
                {
                    coverage_area_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coverage_area_category_projection", x => new { x.coverage_area_id, x.category_code });
                });

            migrationBuilder.CreateTable(
                name: "coverage_area_projection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    shape = table.Column<Geometry>(type: "geometry (geometry)", nullable: true),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    covers_all_categories = table.Column<bool>(type: "boolean", nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coverage_area_projection", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_coverage_area_category_projection_category",
                table: "coverage_area_category_projection",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_coverage_area_projection_organization",
                table: "coverage_area_projection",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_coverage_area_projection_shape",
                table: "coverage_area_projection",
                column: "shape")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_coverage_area_projection_validity",
                table: "coverage_area_projection",
                columns: new[] { "city_code", "valid_from", "valid_to" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coverage_area_category_projection");

            migrationBuilder.DropTable(
                name: "coverage_area_projection");
        }
    }
}
