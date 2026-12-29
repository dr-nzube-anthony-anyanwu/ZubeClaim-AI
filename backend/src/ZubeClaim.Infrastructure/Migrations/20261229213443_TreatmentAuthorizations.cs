using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TreatmentAuthorizations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "needs_authorization",
                schema: "app",
                table: "plan_services",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "state",
                schema: "app",
                table: "notices",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40);

            migrationBuilder.AlterColumn<Guid>(
                name: "claim_id",
                schema: "app",
                table: "notices",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "authorization_id",
                schema: "app",
                table: "notices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "authorization_state",
                schema: "app",
                table: "notices",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "authorization_days",
                schema: "app",
                table: "insurer_settings",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<Guid>(
                name: "authorization_id",
                schema: "app",
                table: "claims",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "authorizations",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    eligibility_check_id = table.Column<Guid>(type: "uuid", nullable: false),
                    creation_key = table.Column<Guid>(type: "uuid", nullable: false),
                    treatment_date = table.Column<DateOnly>(type: "date", nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    late_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    assigned_to = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    valid_from = table.Column<DateOnly>(type: "date", nullable: true),
                    valid_until = table.Column<DateOnly>(type: "date", nullable: true),
                    held_until = table.Column<DateOnly>(type: "date", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorizations", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorizations_eligibility_checks_eligibility_check_id",
                        column: x => x.eligibility_check_id,
                        principalSchema: "app",
                        principalTable: "eligibility_checks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorizations_enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalSchema: "app",
                        principalTable: "enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorizations_insured_members_member_id",
                        column: x => x.member_id,
                        principalSchema: "app",
                        principalTable: "insured_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorizations_organizations_insurer_id",
                        column: x => x.insurer_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorizations_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "authorization_decisions",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    round = table.Column<int>(type: "integer", nullable: false),
                    outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    allowed = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    insurer_pays = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    rule_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    needs_second_approval = table.Column<bool>(type: "boolean", nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorization_decisions", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorization_decisions_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "authorization_events",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_version = table.Column<int>(type: "integer", nullable: false),
                    from = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    to = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorization_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorization_events_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "authorization_lines",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    service_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorization_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorization_lines_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "authorization_confirmations",
                schema: "app",
                columns: table => new
                {
                    decision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agreed = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    by = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorization_confirmations", x => x.decision_id);
                    table.ForeignKey(
                        name: "FK_authorization_confirmations_authorization_decisions_decisio~",
                        column: x => x.decision_id,
                        principalSchema: "app",
                        principalTable: "authorization_decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "authorization_decision_lines",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    units = table.Column<int>(type: "integer", nullable: false),
                    unit_cap = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    allowed = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    member_pays = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    insurer_pays = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorization_decision_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorization_decision_lines_authorization_decisions_decisi~",
                        column: x => x.decision_id,
                        principalSchema: "app",
                        principalTable: "authorization_decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorization_decision_lines_authorization_lines_line_id",
                        column: x => x.line_id,
                        principalSchema: "app",
                        principalTable: "authorization_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "authorization_holds",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    benefit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    benefit_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    units = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    held_until = table.Column<DateOnly>(type: "date", nullable: true),
                    kept_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorization_holds", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorization_holds_authorization_decision_lines_decision_l~",
                        column: x => x.decision_line_id,
                        principalSchema: "app",
                        principalTable: "authorization_decision_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorization_holds_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorization_holds_claims_kept_by",
                        column: x => x.kept_by,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorization_holds_plan_benefits_benefit_id",
                        column: x => x.benefit_id,
                        principalSchema: "app",
                        principalTable: "plan_benefits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorization_holds_plan_versions_plan_version_id",
                        column: x => x.plan_version_id,
                        principalSchema: "app",
                        principalTable: "plan_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notices_authorization_id",
                schema: "app",
                table: "notices",
                column: "authorization_id");

            migrationBuilder.CreateIndex(
                name: "IX_claims_authorization_id",
                schema: "app",
                table: "claims",
                column: "authorization_id",
                unique: true,
                filter: "authorization_id IS NOT NULL AND state <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_decision_lines_decision_id_line_id",
                schema: "app",
                table: "authorization_decision_lines",
                columns: new[] { "decision_id", "line_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_authorization_decision_lines_line_id",
                schema: "app",
                table: "authorization_decision_lines",
                column: "line_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_decisions_authorization_id_round",
                schema: "app",
                table: "authorization_decisions",
                columns: new[] { "authorization_id", "round" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_authorization_events_authorization_id_authorization_version",
                schema: "app",
                table: "authorization_events",
                columns: new[] { "authorization_id", "authorization_version" });

            migrationBuilder.CreateIndex(
                name: "IX_authorization_holds_authorization_id",
                schema: "app",
                table: "authorization_holds",
                column: "authorization_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_holds_benefit_id",
                schema: "app",
                table: "authorization_holds",
                column: "benefit_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_holds_decision_line_id",
                schema: "app",
                table: "authorization_holds",
                column: "decision_line_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_authorization_holds_kept_by",
                schema: "app",
                table: "authorization_holds",
                column: "kept_by");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_holds_member_id",
                schema: "app",
                table: "authorization_holds",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_holds_plan_version_id",
                schema: "app",
                table: "authorization_holds",
                column: "plan_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_lines_authorization_id_service_code",
                schema: "app",
                table: "authorization_lines",
                columns: new[] { "authorization_id", "service_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_code",
                schema: "app",
                table: "authorizations",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_eligibility_check_id",
                schema: "app",
                table: "authorizations",
                column: "eligibility_check_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_enrollment_id",
                schema: "app",
                table: "authorizations",
                column: "enrollment_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_insurer_id_state",
                schema: "app",
                table: "authorizations",
                columns: new[] { "insurer_id", "state" });

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_member_id",
                schema: "app",
                table: "authorizations",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_provider_id_creation_key",
                schema: "app",
                table: "authorizations",
                columns: new[] { "provider_id", "creation_key" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_claims_authorizations_authorization_id",
                schema: "app",
                table: "claims",
                column: "authorization_id",
                principalSchema: "app",
                principalTable: "authorizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_notices_authorizations_authorization_id",
                schema: "app",
                table: "notices",
                column: "authorization_id",
                principalSchema: "app",
                principalTable: "authorizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_claims_authorizations_authorization_id",
                schema: "app",
                table: "claims");

            migrationBuilder.DropForeignKey(
                name: "FK_notices_authorizations_authorization_id",
                schema: "app",
                table: "notices");

            migrationBuilder.DropTable(
                name: "authorization_confirmations",
                schema: "app");

            migrationBuilder.DropTable(
                name: "authorization_events",
                schema: "app");

            migrationBuilder.DropTable(
                name: "authorization_holds",
                schema: "app");

            migrationBuilder.DropTable(
                name: "authorization_decision_lines",
                schema: "app");

            migrationBuilder.DropTable(
                name: "authorization_decisions",
                schema: "app");

            migrationBuilder.DropTable(
                name: "authorization_lines",
                schema: "app");

            migrationBuilder.DropTable(
                name: "authorizations",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "IX_notices_authorization_id",
                schema: "app",
                table: "notices");

            migrationBuilder.DropIndex(
                name: "IX_claims_authorization_id",
                schema: "app",
                table: "claims");

            migrationBuilder.DropColumn(
                name: "needs_authorization",
                schema: "app",
                table: "plan_services");

            migrationBuilder.DropColumn(
                name: "authorization_id",
                schema: "app",
                table: "notices");

            migrationBuilder.DropColumn(
                name: "authorization_state",
                schema: "app",
                table: "notices");

            migrationBuilder.DropColumn(
                name: "authorization_days",
                schema: "app",
                table: "insurer_settings");

            migrationBuilder.DropColumn(
                name: "authorization_id",
                schema: "app",
                table: "claims");

            migrationBuilder.AlterColumn<string>(
                name: "state",
                schema: "app",
                table: "notices",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "claim_id",
                schema: "app",
                table: "notices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
