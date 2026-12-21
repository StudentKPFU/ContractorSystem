using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGeometryProjections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_facility_projection_location",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "location",
                table: "facility_projection");

            migrationBuilder.AddColumn<Geometry>(
                name: "centerline",
                table: "street_projection",
                type: "geometry (geometry)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "area_sqm",
                table: "facility_projection",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "facility_projection",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "floors",
                table: "facility_projection",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "length_meters",
                table: "facility_projection",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Geometry>(
                name: "shape",
                table: "facility_projection",
                type: "geometry (geometry)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "year_built",
                table: "facility_projection",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Geometry>(
                name: "boundary",
                table: "city_projection",
                type: "geometry (geometry)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_street_projection_centerline",
                table: "street_projection",
                column: "centerline")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_facility_projection_shape",
                table: "facility_projection",
                column: "shape")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_city_projection_boundary",
                table: "city_projection",
                column: "boundary")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_street_projection_centerline",
                table: "street_projection");

            migrationBuilder.DropIndex(
                name: "ix_facility_projection_shape",
                table: "facility_projection");

            migrationBuilder.DropIndex(
                name: "ix_city_projection_boundary",
                table: "city_projection");

            migrationBuilder.DropColumn(
                name: "centerline",
                table: "street_projection");

            migrationBuilder.DropColumn(
                name: "area_sqm",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "description",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "floors",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "length_meters",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "shape",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "year_built",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "boundary",
                table: "city_projection");

            migrationBuilder.AddColumn<Point>(
                name: "location",
                table: "facility_projection",
                type: "geometry (point)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_facility_projection_location",
                table: "facility_projection",
                column: "location")
                .Annotation("Npgsql:IndexMethod", "gist");
        }
    }
}
