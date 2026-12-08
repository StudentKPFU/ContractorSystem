using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispatchService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNsiProjections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "asset_kind_projection",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    geometry_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    category_group = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    has_floors = table.Column<bool>(type: "boolean", nullable: false),
                    has_length = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asset_kind_projection", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "category_projection",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    parent_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    default_priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    duplicate_window_hours = table.Column<int>(type: "integer", nullable: false),
                    duplicate_radius_meters = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_category_projection", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "city_projection",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_city_projection", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "facility_address_projection",
                columns: table => new
                {
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    street = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    house = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    building = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entrance_info = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    postal_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_address_projection", x => new { x.facility_id, x.street, x.house, x.building });
                });

            migrationBuilder.CreateTable(
                name: "facility_projection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    asset_kind_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    parent_ref_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    street_id = table.Column<Guid>(type: "uuid", nullable: true),
                    location_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_projection", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "facility_responsibility_projection",
                columns: table => new
                {
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_responsibility_projection", x => new { x.facility_id, x.category_code, x.valid_from });
                });

            migrationBuilder.CreateTable(
                name: "organization_projection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    city_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    organization_type_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    legal_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_independent_crew = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization_projection", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "projection_state",
                columns: table => new
                {
                    scope = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    synced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    row_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_projection_state", x => x.scope);
                });

            migrationBuilder.CreateTable(
                name: "sla_rule_projection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    city_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reaction_minutes = table.Column<int>(type: "integer", nullable: false),
                    resolution_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sla_rule_projection", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "street_projection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name_full = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_street_projection", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "team_member_projection",
                columns: table => new
                {
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_in_team = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    left_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_member_projection", x => new { x.team_id, x.employee_id });
                });

            migrationBuilder.CreateTable(
                name: "team_projection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    foreman_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    member_count = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_team_projection", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "worker_projection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    can_be_lead = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_worker_projection", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facility_address_projection_facility",
                table: "facility_address_projection",
                column: "facility_id");

            migrationBuilder.CreateIndex(
                name: "ix_facility_projection_city_active",
                table: "facility_projection",
                columns: new[] { "city_code", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_facility_projection_street",
                table: "facility_projection",
                column: "street_id");

            migrationBuilder.CreateIndex(
                name: "ix_facility_responsibility_projection_lookup",
                table: "facility_responsibility_projection",
                columns: new[] { "facility_id", "category_code" });

            migrationBuilder.CreateIndex(
                name: "ix_facility_responsibility_projection_organization",
                table: "facility_responsibility_projection",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_sla_rule_projection_lookup",
                table: "sla_rule_projection",
                columns: new[] { "city_code", "category_code", "priority" });

            migrationBuilder.CreateIndex(
                name: "ix_team_member_projection_employee",
                table: "team_member_projection",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_team_projection_organization",
                table: "team_projection",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_worker_projection_organization_status",
                table: "worker_projection",
                columns: new[] { "organization_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asset_kind_projection");

            migrationBuilder.DropTable(
                name: "category_projection");

            migrationBuilder.DropTable(
                name: "city_projection");

            migrationBuilder.DropTable(
                name: "facility_address_projection");

            migrationBuilder.DropTable(
                name: "facility_projection");

            migrationBuilder.DropTable(
                name: "facility_responsibility_projection");

            migrationBuilder.DropTable(
                name: "organization_projection");

            migrationBuilder.DropTable(
                name: "projection_state");

            migrationBuilder.DropTable(
                name: "sla_rule_projection");

            migrationBuilder.DropTable(
                name: "street_projection");

            migrationBuilder.DropTable(
                name: "team_member_projection");

            migrationBuilder.DropTable(
                name: "team_projection");

            migrationBuilder.DropTable(
                name: "worker_projection");
        }
    }
}
