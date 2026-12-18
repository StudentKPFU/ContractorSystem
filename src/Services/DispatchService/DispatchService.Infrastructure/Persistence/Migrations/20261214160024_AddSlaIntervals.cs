using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSlaIntervals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "accepted_at",
                table: "work_order",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "accepted_by",
                table: "work_order",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "city_code",
                table: "work_order",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "close_reason",
                table: "work_order",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "closed_at",
                table: "work_order",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "manual_review_reason",
                table: "work_order",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rejected_at",
                table: "work_order",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "rejected_by",
                table: "work_order",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "work_order",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "resolved_at",
                table: "work_order",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sla_interval",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    interval_index = table.Column<int>(type: "integer", nullable: false),
                    sla_rule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    trigger_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reaction_deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolution_deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    stopped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    stop_reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sla_interval", x => x.id);
                    table.CheckConstraint("ck_sla_interval_deadlines", "resolution_deadline >= reaction_deadline");
                    table.CheckConstraint("ck_sla_interval_interval_index", "interval_index >= 1");
                    table.CheckConstraint("ck_sla_interval_stop", "(stopped_at IS NULL) = (stop_reason IS NULL)");
                    table.ForeignKey(
                        name: "FK_sla_interval_work_order_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sla_interval_active_reaction_deadline",
                table: "sla_interval",
                column: "reaction_deadline",
                filter: "stopped_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_sla_interval_active_resolution_deadline",
                table: "sla_interval",
                column: "resolution_deadline",
                filter: "stopped_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "uq_sla_interval_active",
                table: "sla_interval",
                column: "work_order_id",
                unique: true,
                filter: "stopped_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "uq_sla_interval_work_order_index",
                table: "sla_interval",
                columns: new[] { "work_order_id", "interval_index" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sla_interval");

            migrationBuilder.DropColumn(
                name: "accepted_at",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "accepted_by",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "city_code",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "close_reason",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "manual_review_reason",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "rejected_at",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "rejected_by",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "work_order");

            migrationBuilder.DropColumn(
                name: "resolved_at",
                table: "work_order");
        }
    }
}
