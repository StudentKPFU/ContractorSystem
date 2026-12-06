using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "work_order",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    primary_incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    contractor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    projection_version = table.Column<long>(type: "bigint", nullable: false),
                    assignment_version = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "work_order_incident",
                columns: table => new
                {
                    work_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    incident_latitude = table.Column<double>(type: "double precision", nullable: false),
                    incident_longitude = table.Column<double>(type: "double precision", nullable: false),
                    incident_asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    incident_registered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    link_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    linked_by = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    link_reason = table.Column<string>(type: "text", nullable: true),
                    linked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_incident", x => new { x.work_order_id, x.incident_id });
                    table.ForeignKey(
                        name: "fk_work_order_incident_work_order",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_order_contractor_status",
                table: "work_order",
                columns: new[] { "contractor_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_work_order_incident_incident_id",
                table: "work_order_incident",
                column: "incident_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_order_incident");

            migrationBuilder.DropTable(
                name: "work_order");
        }
    }
}
