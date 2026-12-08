using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NSIService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialNsi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "asset_kind",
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
                    table.PrimaryKey("PK_asset_kind", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "city",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_city", x => x.id);
                    table.UniqueConstraint("ak_city_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "incident_category",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    parent_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    default_priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    duplicate_window_hours = table.Column<int>(type: "integer", nullable: false),
                    duplicate_radius_meters = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_incident_category", x => x.id);
                    table.UniqueConstraint("ak_incident_category_code", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "nsi_catalog_version",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    version_number = table.Column<long>(type: "bigint", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_nsi_catalog_version", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "organization_type",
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
                    table.PrimaryKey("PK_organization_type", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "street",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name_full = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_street", x => x.id);
                    table.ForeignKey(
                        name: "fk_street_city",
                        column: x => x.city_id,
                        principalTable: "city",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sla_rule",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    city_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reaction_minutes = table.Column<int>(type: "integer", nullable: false),
                    resolution_minutes = table.Column<int>(type: "integer", nullable: false),
                    catalog_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sla_rule", x => x.id);
                    table.ForeignKey(
                        name: "fk_sla_rule_catalog_version",
                        column: x => x.catalog_version_id,
                        principalTable: "nsi_catalog_version",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sla_rule_category",
                        column: x => x.category_code,
                        principalTable: "incident_category",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sla_rule_city",
                        column: x => x.city_code,
                        principalTable: "city",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "organization",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_type_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    legal_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    inn = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    kpp = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_independent_crew = table.Column<bool>(type: "boolean", nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_organization", x => x.id);
                    table.ForeignKey(
                        name: "fk_organization_city",
                        column: x => x.city_id,
                        principalTable: "city",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_organization_type",
                        column: x => x.organization_type_code,
                        principalTable: "organization_type",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "facility",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    city_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_kind_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    parent_ref_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    length_meters = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    area_sqm = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    floors = table.Column<int>(type: "integer", nullable: true),
                    year_built = table.Column<int>(type: "integer", nullable: true),
                    street_id = table.Column<Guid>(type: "uuid", nullable: true),
                    location_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    catalog_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility", x => x.id);
                    table.ForeignKey(
                        name: "fk_facility_asset_kind",
                        column: x => x.asset_kind_code,
                        principalTable: "asset_kind",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_facility_catalog_version",
                        column: x => x.catalog_version_id,
                        principalTable: "nsi_catalog_version",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_facility_city",
                        column: x => x.city_id,
                        principalTable: "city",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_facility_street",
                        column: x => x.street_id,
                        principalTable: "street",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "sla_rule_version",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sla_rule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<long>(type: "bigint", nullable: false),
                    reaction_minutes = table.Column<int>(type: "integer", nullable: false),
                    resolution_minutes = table.Column<int>(type: "integer", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    changed_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sla_rule_version", x => x.id);
                    table.ForeignKey(
                        name: "fk_sla_rule_version_rule",
                        column: x => x.sla_rule_id,
                        principalTable: "sla_rule",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "contractor_team_ref",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    foreman_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    member_count = table.Column<int>(type: "integer", nullable: false),
                    catalog_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contractor_team_ref", x => x.id);
                    table.ForeignKey(
                        name: "fk_contractor_team_catalog_version",
                        column: x => x.catalog_version_id,
                        principalTable: "nsi_catalog_version",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_contractor_team_organization",
                        column: x => x.organization_id,
                        principalTable: "organization",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "employee",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    can_be_lead = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employee", x => x.id);
                    table.ForeignKey(
                        name: "fk_employee_organization",
                        column: x => x.organization_id,
                        principalTable: "organization",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "facility_address",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    street = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    house = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    building = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    entrance_info = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    postal_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_address", x => x.id);
                    table.ForeignKey(
                        name: "fk_facility_address_facility",
                        column: x => x.facility_id,
                        principalTable: "facility",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "facility_responsibility",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    valid_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    valid_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    assigned_by = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_responsibility", x => x.id);
                    table.ForeignKey(
                        name: "fk_facility_responsibility_category",
                        column: x => x.category_code,
                        principalTable: "incident_category",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_facility_responsibility_facility",
                        column: x => x.facility_id,
                        principalTable: "facility",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_facility_responsibility_organization",
                        column: x => x.organization_id,
                        principalTable: "organization",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "team_member",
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
                    table.PrimaryKey("PK_team_member", x => new { x.team_id, x.employee_id });
                    table.ForeignKey(
                        name: "fk_team_member_employee",
                        column: x => x.employee_id,
                        principalTable: "employee",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_team_member_team",
                        column: x => x.team_id,
                        principalTable: "contractor_team_ref",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_contractor_team_organization",
                table: "contractor_team_ref",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "IX_contractor_team_ref_catalog_version_id",
                table: "contractor_team_ref",
                column: "catalog_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_employee_organization_status",
                table: "employee",
                columns: new[] { "organization_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_facility_asset_kind",
                table: "facility",
                column: "asset_kind_code");

            migrationBuilder.CreateIndex(
                name: "IX_facility_catalog_version_id",
                table: "facility",
                column: "catalog_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_facility_city_active",
                table: "facility",
                columns: new[] { "city_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_facility_street",
                table: "facility",
                column: "street_id");

            migrationBuilder.CreateIndex(
                name: "uq_facility_address_primary",
                table: "facility_address",
                column: "facility_id",
                unique: true,
                filter: "is_primary");

            migrationBuilder.CreateIndex(
                name: "IX_facility_responsibility_category_code",
                table: "facility_responsibility",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_facility_responsibility_organization",
                table: "facility_responsibility",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "uq_facility_responsibility_active",
                table: "facility_responsibility",
                columns: new[] { "facility_id", "category_code" },
                unique: true,
                filter: "valid_to IS NULL");

            migrationBuilder.CreateIndex(
                name: "uq_nsi_catalog_version",
                table: "nsi_catalog_version",
                columns: new[] { "scope", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_organization_city",
                table: "organization",
                column: "city_id");

            migrationBuilder.CreateIndex(
                name: "IX_organization_organization_type_code",
                table: "organization",
                column: "organization_type_code");

            migrationBuilder.CreateIndex(
                name: "uq_organization_code",
                table: "organization",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sla_rule_catalog_version_id",
                table: "sla_rule",
                column: "catalog_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_sla_rule_category_code",
                table: "sla_rule",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_sla_rule_lookup",
                table: "sla_rule",
                columns: new[] { "city_code", "category_code", "priority" });

            migrationBuilder.CreateIndex(
                name: "uq_sla_rule_version",
                table: "sla_rule_version",
                columns: new[] { "sla_rule_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_street_city_name",
                table: "street",
                columns: new[] { "city_id", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_team_member_employee",
                table: "team_member",
                column: "employee_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "facility_address");

            migrationBuilder.DropTable(
                name: "facility_responsibility");

            migrationBuilder.DropTable(
                name: "sla_rule_version");

            migrationBuilder.DropTable(
                name: "team_member");

            migrationBuilder.DropTable(
                name: "facility");

            migrationBuilder.DropTable(
                name: "sla_rule");

            migrationBuilder.DropTable(
                name: "employee");

            migrationBuilder.DropTable(
                name: "contractor_team_ref");

            migrationBuilder.DropTable(
                name: "asset_kind");

            migrationBuilder.DropTable(
                name: "street");

            migrationBuilder.DropTable(
                name: "incident_category");

            migrationBuilder.DropTable(
                name: "nsi_catalog_version");

            migrationBuilder.DropTable(
                name: "organization");

            migrationBuilder.DropTable(
                name: "city");

            migrationBuilder.DropTable(
                name: "organization_type");
        }
    }
}
