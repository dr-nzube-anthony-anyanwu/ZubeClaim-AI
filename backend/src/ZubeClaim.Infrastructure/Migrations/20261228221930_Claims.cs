using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Claims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "claims",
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
                    service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    current_revision = table.Column<int>(type: "integer", nullable: false),
                    assigned_to = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claims", x => x.id);
                    table.ForeignKey(
                        name: "FK_claims_eligibility_checks_eligibility_check_id",
                        column: x => x.eligibility_check_id,
                        principalSchema: "app",
                        principalTable: "eligibility_checks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claims_enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalSchema: "app",
                        principalTable: "enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claims_insured_members_member_id",
                        column: x => x.member_id,
                        principalSchema: "app",
                        principalTable: "insured_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claims_organizations_insurer_id",
                        column: x => x.insurer_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claims_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_events",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    to = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_events_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_revisions",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    total = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    submitted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_revisions", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_revisions_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notices",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notices", x => x.id);
                    table.ForeignKey(
                        name: "FK_notices_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_decisions",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    round = table.Column<int>(type: "integer", nullable: false),
                    outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    submitted = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    allowed = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    member_pays = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    insurer_pays = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    rule_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_decisions", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_decisions_claim_revisions_revision_id",
                        column: x => x.revision_id,
                        principalSchema: "app",
                        principalTable: "claim_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claim_decisions_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_documents",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    content_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    size = table.Column<int>(type: "integer", nullable: false),
                    sha256 = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                    scan = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_documents", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_documents_claim_revisions_revision_id",
                        column: x => x.revision_id,
                        principalSchema: "app",
                        principalTable: "claim_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claim_documents_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_lines",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    service_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_lines_claim_revisions_revision_id",
                        column: x => x.revision_id,
                        principalSchema: "app",
                        principalTable: "claim_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "benefit_reservations",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_benefit_reservations", x => x.id);
                    table.ForeignKey(
                        name: "FK_benefit_reservations_claim_decisions_decision_id",
                        column: x => x.decision_id,
                        principalSchema: "app",
                        principalTable: "claim_decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_benefit_reservations_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_benefit_reservations_plan_versions_plan_version_id",
                        column: x => x.plan_version_id,
                        principalSchema: "app",
                        principalTable: "plan_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_decision_lines",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    finding = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    allowed = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    member_pays = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    insurer_pays = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_decision_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_decision_lines_claim_decisions_decision_id",
                        column: x => x.decision_id,
                        principalSchema: "app",
                        principalTable: "claim_decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claim_decision_lines_claim_lines_line_id",
                        column: x => x.line_id,
                        principalSchema: "app",
                        principalTable: "claim_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_benefit_reservations_claim_id",
                schema: "app",
                table: "benefit_reservations",
                column: "claim_id",
                unique: true,
                filter: "released_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_benefit_reservations_decision_id",
                schema: "app",
                table: "benefit_reservations",
                column: "decision_id");

            migrationBuilder.CreateIndex(
                name: "IX_benefit_reservations_member_id_plan_version_id",
                schema: "app",
                table: "benefit_reservations",
                columns: new[] { "member_id", "plan_version_id" });

            migrationBuilder.CreateIndex(
                name: "IX_benefit_reservations_plan_version_id",
                schema: "app",
                table: "benefit_reservations",
                column: "plan_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_claim_decision_lines_decision_id_line_id",
                schema: "app",
                table: "claim_decision_lines",
                columns: new[] { "decision_id", "line_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_claim_decision_lines_line_id",
                schema: "app",
                table: "claim_decision_lines",
                column: "line_id");

            migrationBuilder.CreateIndex(
                name: "IX_claim_decisions_claim_id_round",
                schema: "app",
                table: "claim_decisions",
                columns: new[] { "claim_id", "round" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_claim_decisions_revision_id",
                schema: "app",
                table: "claim_decisions",
                column: "revision_id");

            migrationBuilder.CreateIndex(
                name: "IX_claim_documents_claim_id",
                schema: "app",
                table: "claim_documents",
                column: "claim_id");

            migrationBuilder.CreateIndex(
                name: "IX_claim_documents_revision_id",
                schema: "app",
                table: "claim_documents",
                column: "revision_id");

            migrationBuilder.CreateIndex(
                name: "IX_claim_events_claim_id_at",
                schema: "app",
                table: "claim_events",
                columns: new[] { "claim_id", "at" });

            migrationBuilder.CreateIndex(
                name: "IX_claim_lines_revision_id",
                schema: "app",
                table: "claim_lines",
                column: "revision_id");

            migrationBuilder.CreateIndex(
                name: "IX_claim_revisions_claim_id_number",
                schema: "app",
                table: "claim_revisions",
                columns: new[] { "claim_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_claims_eligibility_check_id",
                schema: "app",
                table: "claims",
                column: "eligibility_check_id");

            migrationBuilder.CreateIndex(
                name: "IX_claims_enrollment_id",
                schema: "app",
                table: "claims",
                column: "enrollment_id");

            migrationBuilder.CreateIndex(
                name: "IX_claims_insurer_id_state",
                schema: "app",
                table: "claims",
                columns: new[] { "insurer_id", "state" });

            migrationBuilder.CreateIndex(
                name: "IX_claims_member_id",
                schema: "app",
                table: "claims",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "IX_claims_provider_id_creation_key",
                schema: "app",
                table: "claims",
                columns: new[] { "provider_id", "creation_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notices_claim_id",
                schema: "app",
                table: "notices",
                column: "claim_id");

            migrationBuilder.CreateIndex(
                name: "IX_notices_organization_id_created_at",
                schema: "app",
                table: "notices",
                columns: new[] { "organization_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "benefit_reservations",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claim_decision_lines",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claim_documents",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claim_events",
                schema: "app");

            migrationBuilder.DropTable(
                name: "notices",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claim_decisions",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claim_lines",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claim_revisions",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claims",
                schema: "app");
        }
    }
}
