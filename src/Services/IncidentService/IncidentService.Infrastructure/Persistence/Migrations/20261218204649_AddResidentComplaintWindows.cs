using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IncidentService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddResidentComplaintWindows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "incident_complaint_window",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_work_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_incident_complaint_window", x => x.id);
                    table.CheckConstraint("ck_incident_complaint_window_expires", "expires_at > opened_at");
                    table.ForeignKey(
                        name: "fk_incident_complaint_window_incident",
                        column: x => x.incident_id,
                        principalTable: "incident",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "resident_decision",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    complaint_window_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resident_decision", x => x.id);
                    table.CheckConstraint("ck_resident_decision_rejected_comment", "decision <> 'Rejected' OR comment IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_resident_decision_incident",
                        column: x => x.incident_id,
                        principalTable: "incident",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_resident_decision_window",
                        column: x => x.complaint_window_id,
                        principalTable: "incident_complaint_window",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_incident_complaint_window_status_expires",
                table: "incident_complaint_window",
                columns: new[] { "status", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "uq_incident_complaint_window_open",
                table: "incident_complaint_window",
                column: "incident_id",
                unique: true,
                filter: "status = 'Open'");

            migrationBuilder.CreateIndex(
                name: "uq_incident_complaint_window_source",
                table: "incident_complaint_window",
                columns: new[] { "incident_id", "source_work_order_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resident_decision_incident",
                table: "resident_decision",
                column: "incident_id");

            migrationBuilder.CreateIndex(
                name: "uq_resident_decision_window",
                table: "resident_decision",
                column: "complaint_window_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "resident_decision");

            migrationBuilder.DropTable(
                name: "incident_complaint_window");
        }
    }
}
