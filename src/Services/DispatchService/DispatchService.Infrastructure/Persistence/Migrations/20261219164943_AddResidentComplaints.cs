using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddResidentComplaints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "incident_address_text",
                table: "work_order_incident",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "source_complaint_id",
                table: "work_order",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "resident_complaint",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_work_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    source_event_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resident_complaint", x => x.id);
                    table.ForeignKey(
                        name: "fk_resident_complaint_source_work_order",
                        column: x => x.source_work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_order_source_complaint",
                table: "work_order",
                column: "source_complaint_id");

            migrationBuilder.CreateIndex(
                name: "ix_resident_complaint_incident",
                table: "resident_complaint",
                column: "incident_id");

            migrationBuilder.CreateIndex(
                name: "uq_resident_complaint_source_event",
                table: "resident_complaint",
                column: "source_event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_resident_complaint_work_order_incident",
                table: "resident_complaint",
                columns: new[] { "source_work_order_id", "incident_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_work_order_source_complaint",
                table: "work_order",
                column: "source_complaint_id",
                principalTable: "resident_complaint",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_work_order_source_complaint",
                table: "work_order");

            migrationBuilder.DropTable(
                name: "resident_complaint");

            migrationBuilder.DropIndex(
                name: "ix_work_order_source_complaint",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "incident_address_text",
                table: "work_order_incident");

            migrationBuilder.DropColumn(
                name: "source_complaint_id",
                table: "work_order");
        }
    }
}
