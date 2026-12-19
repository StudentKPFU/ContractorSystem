using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddManualReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "manual_review",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    resident_comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    decision_reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    new_contractor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    result_work_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_manual_review", x => x.id);
                    table.CheckConstraint("ck_manual_review_decided_fields", "(status = 'Open' AND decision IS NULL AND decision_reason IS NULL AND decided_by IS NULL AND decided_at IS NULL) OR (status = 'Decided' AND decision IS NOT NULL AND decision_reason IS NOT NULL AND decided_by IS NOT NULL AND decided_at IS NOT NULL)");
                    table.CheckConstraint("ck_manual_review_reassign", "decision IS DISTINCT FROM 'ReassignContractor' OR (new_contractor_id IS NOT NULL AND result_work_order_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_manual_review_result_work_order",
                        column: x => x.result_work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_manual_review_work_order",
                        column: x => x.work_order_id,
                        principalTable: "work_order",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_manual_review_queue",
                table: "manual_review",
                columns: new[] { "status", "kind", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_manual_review_result_work_order_id",
                table: "manual_review",
                column: "result_work_order_id");

            migrationBuilder.CreateIndex(
                name: "uq_manual_review_open_work_order",
                table: "manual_review",
                column: "work_order_id",
                unique: true,
                filter: "status = 'Open'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "manual_review");
        }
    }
}
