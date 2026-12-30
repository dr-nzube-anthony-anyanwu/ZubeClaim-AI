using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Visits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The generated code wanted to rename authorization_id to visit_id, which would have mixed up both. A new column instead;
            // the old one goes at the end, after its links were copied and compared.
            migrationBuilder.Sql("DROP TRIGGER guard_authorization_use ON app.claims; DROP TRIGGER keep_hold ON app.claims;");

            migrationBuilder.AddColumn<Guid>(
                name: "visit_id",
                schema: "app",
                table: "claims",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "authorization_id",
                schema: "app",
                table: "claim_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "visit_id",
                schema: "app",
                table: "authorizations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "claim_authorizations",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    linked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_authorizations", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_authorizations_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_claim_authorizations_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visits",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    eligibility_check_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    referred_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    referred_on = table.Column<DateOnly>(type: "date", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_visits", x => x.id);
                    table.ForeignKey(
                        name: "FK_visits_eligibility_checks_eligibility_check_id",
                        column: x => x.eligibility_check_id,
                        principalSchema: "app",
                        principalTable: "eligibility_checks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_visits_enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalSchema: "app",
                        principalTable: "enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_visits_insured_members_member_id",
                        column: x => x.member_id,
                        principalSchema: "app",
                        principalTable: "insured_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_visits_organizations_insurer_id",
                        column: x => x.insurer_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_visits_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "visit_lines",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    service_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    eye = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_visit_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_visit_lines_visits_visit_id",
                        column: x => x.visit_id,
                        principalSchema: "app",
                        principalTable: "visits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_claims_visit_id",
                schema: "app",
                table: "claims",
                column: "visit_id",
                unique: true,
                filter: "visit_id IS NOT NULL AND state <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_claim_lines_authorization_id",
                schema: "app",
                table: "claim_lines",
                column: "authorization_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_visit_id",
                schema: "app",
                table: "authorizations",
                column: "visit_id");

            migrationBuilder.CreateIndex(
                name: "IX_claim_authorizations_authorization_id",
                schema: "app",
                table: "claim_authorizations",
                column: "authorization_id",
                unique: true,
                filter: "ended_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_claim_authorizations_claim_id",
                schema: "app",
                table: "claim_authorizations",
                column: "claim_id");

            migrationBuilder.CreateIndex(
                name: "IX_visit_lines_visit_id",
                schema: "app",
                table: "visit_lines",
                column: "visit_id");

            migrationBuilder.CreateIndex(
                name: "IX_visits_eligibility_check_id",
                schema: "app",
                table: "visits",
                column: "eligibility_check_id");

            migrationBuilder.CreateIndex(
                name: "IX_visits_enrollment_id",
                schema: "app",
                table: "visits",
                column: "enrollment_id");

            migrationBuilder.CreateIndex(
                name: "IX_visits_insurer_id",
                schema: "app",
                table: "visits",
                column: "insurer_id");

            migrationBuilder.CreateIndex(
                name: "IX_visits_member_id",
                schema: "app",
                table: "visits",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "IX_visits_provider_id_created_at",
                schema: "app",
                table: "visits",
                columns: new[] { "provider_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_visits_provider_id_enrollment_id_service_date",
                schema: "app",
                table: "visits",
                columns: new[] { "provider_id", "enrollment_id", "service_date" },
                unique: true,
                filter: "state = 'Open'");

            migrationBuilder.AddForeignKey(
                name: "FK_authorizations_visits_visit_id",
                schema: "app",
                table: "authorizations",
                column: "visit_id",
                principalSchema: "app",
                principalTable: "visits",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_claim_lines_authorizations_authorization_id",
                schema: "app",
                table: "claim_lines",
                column: "authorization_id",
                principalSchema: "app",
                principalTable: "authorizations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_claims_visits_visit_id",
                schema: "app",
                table: "claims",
                column: "visit_id",
                principalSchema: "app",
                principalTable: "visits",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // A cancelled claim gave its authorization back, so its link is copied as ended.
            migrationBuilder.Sql("""
                INSERT INTO app.claim_authorizations (id, claim_id, authorization_id, linked_at, ended_at)
                  SELECT gen_random_uuid(), c.id, c.authorization_id, c.created_at, CASE WHEN c.state = 'Cancelled' THEN now() END FROM app.claims c WHERE c.authorization_id IS NOT NULL;
                DO $$ BEGIN
                  IF EXISTS (SELECT c.id, c.authorization_id, c.state <> 'Cancelled' FROM app.claims c WHERE c.authorization_id IS NOT NULL
                      EXCEPT SELECT l.claim_id, l.authorization_id, l.ended_at IS NULL FROM app.claim_authorizations l)
                    OR (SELECT count(*) FROM app.claims c WHERE c.authorization_id IS NOT NULL) <> (SELECT count(*) FROM app.claim_authorizations) THEN
                    RAISE EXCEPTION 'The links between claims and authorizations were not copied exactly. Nothing was changed.';
                  END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_claims_authorizations_authorization_id",
                schema: "app",
                table: "claims");

            migrationBuilder.DropIndex(
                name: "IX_claims_authorization_id",
                schema: "app",
                table: "claims");

            migrationBuilder.DropColumn(
                name: "authorization_id",
                schema: "app",
                table: "claims");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException("Links are not moved back automatically. Restore a backup or add a new migration.");
    }
}
