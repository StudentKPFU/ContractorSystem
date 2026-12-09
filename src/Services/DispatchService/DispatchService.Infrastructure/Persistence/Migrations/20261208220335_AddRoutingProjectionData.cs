using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRoutingProjectionData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.AddColumn<double>(
                name: "latitude",
                table: "facility_projection",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<Point>(
                name: "location",
                table: "facility_projection",
                type: "geometry (point)",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "longitude",
                table: "facility_projection",
                type: "double precision",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "organization_type_projection",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    can_own_coverage = table.Column<bool>(type: "boolean", nullable: false),
                    can_receive_from_dispatch = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization_type_projection", x => x.code);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facility_projection_location",
                table: "facility_projection",
                column: "location")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "organization_type_projection");

            migrationBuilder.DropIndex(
                name: "ix_facility_projection_location",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "latitude",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "location",
                table: "facility_projection");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "facility_projection");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");
        }
    }
}
