using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace NSIService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCoverageAreas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "coverage_area",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    shape = table.Column<Geometry>(type: "geometry (geometry)", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    covers_all_categories = table.Column<bool>(type: "boolean", nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    catalog_version_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coverage_area", x => x.id);
                    table.CheckConstraint("ck_coverage_area_priority", "priority >= 0");
                    table.CheckConstraint("ck_coverage_area_validity", "valid_to IS NULL OR valid_to > valid_from");
                    table.ForeignKey(
                        name: "fk_coverage_area_catalog_version",
                        column: x => x.catalog_version_id,
                        principalTable: "nsi_catalog_version",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_coverage_area_city",
                        column: x => x.city_id,
                        principalTable: "city",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_coverage_area_organization",
                        column: x => x.organization_id,
                        principalTable: "organization",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "coverage_area_category",
                columns: table => new
                {
                    coverage_area_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coverage_area_category", x => new { x.coverage_area_id, x.category_code });
                    table.ForeignKey(
                        name: "fk_coverage_area_category_area",
                        column: x => x.coverage_area_id,
                        principalTable: "coverage_area",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_coverage_area_category_code",
                        column: x => x.category_code,
                        principalTable: "incident_category",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_coverage_area_catalog_version_id",
                table: "coverage_area",
                column: "catalog_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_coverage_area_city",
                table: "coverage_area",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "ix_coverage_area_organization",
                table: "coverage_area",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_coverage_area_shape",
                table: "coverage_area",
                column: "shape")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_coverage_area_category_category_code",
                table: "coverage_area_category",
                column: "category_code");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coverage_area_category");

            migrationBuilder.DropTable(
                name: "coverage_area");
        }
    }
}
