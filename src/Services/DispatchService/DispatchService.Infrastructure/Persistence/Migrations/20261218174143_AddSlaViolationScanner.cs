using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSlaViolationScanner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reaction_met_at",
                table: "sla_interval",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE sla_interval AS interval
                SET reaction_met_at = work_order.accepted_at
                FROM work_order
                WHERE work_order.id = interval.work_order_id
                  AND work_order.accepted_at IS NOT NULL;
                """);

            migrationBuilder.CreateTable(
                name: "sla_scan_cursor",
                columns: table => new
                {
                    scanner_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    last_scanned_deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sla_scan_cursor", x => x.scanner_name);
                });

            migrationBuilder.CreateTable(
                name: "sla_violation",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sla_interval_id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contractor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    breach_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    deadline_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    overdue_minutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sla_violation", x => x.id);
                    table.CheckConstraint("ck_sla_violation_deadline_before_detection", "deadline_at < detected_at");
                    table.CheckConstraint("ck_sla_violation_overdue_minutes", "overdue_minutes >= 0");
                    table.ForeignKey(
                        name: "FK_sla_violation_sla_interval_sla_interval_id",
                        column: x => x.sla_interval_id,
                        principalTable: "sla_interval",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sla_violation_work_order_detected",
                table: "sla_violation",
                columns: new[] { "work_order_id", "detected_at" });

            migrationBuilder.CreateIndex(
                name: "uq_sla_violation_sla_interval",
                table: "sla_violation",
                column: "sla_interval_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sla_scan_cursor");

            migrationBuilder.DropTable(
                name: "sla_violation");

            migrationBuilder.DropColumn(
                name: "reaction_met_at",
                table: "sla_interval");
        }
    }
}
