using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace NSIService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGeometryShapes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_facility_location",
                table: "facility");

            migrationBuilder.DropColumn(
                name: "location",
                table: "facility");

            migrationBuilder.AddColumn<Geometry>(
                name: "centerline",
                table: "street",
                type: "geometry (geometry)",
                nullable: true);

            migrationBuilder.AddColumn<Geometry>(
                name: "shape",
                table: "facility",
                type: "geometry (geometry)",
                nullable: true);

            migrationBuilder.AddColumn<Geometry>(
                name: "boundary",
                table: "city",
                type: "geometry (geometry)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_street_centerline",
                table: "street",
                column: "centerline")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_facility_shape",
                table: "facility",
                column: "shape")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "ix_city_boundary",
                table: "city",
                column: "boundary")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_street_centerline",
                table: "street");

            migrationBuilder.DropIndex(
                name: "ix_facility_shape",
                table: "facility");

            migrationBuilder.DropIndex(
                name: "ix_city_boundary",
                table: "city");

            migrationBuilder.DropColumn(
                name: "centerline",
                table: "street");

            migrationBuilder.DropColumn(
                name: "shape",
                table: "facility");

            migrationBuilder.DropColumn(
                name: "boundary",
                table: "city");

            migrationBuilder.AddColumn<Point>(
                name: "location",
                table: "facility",
                type: "geometry (point)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_facility_location",
                table: "facility",
                column: "location")
                .Annotation("Npgsql:IndexMethod", "gist");
        }
    }
}
