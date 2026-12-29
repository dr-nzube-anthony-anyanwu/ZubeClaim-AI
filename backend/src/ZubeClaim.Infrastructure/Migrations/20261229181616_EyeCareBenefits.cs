using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EyeCareBenefits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "benefit_id",
                schema: "app",
                table: "plan_services",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                schema: "app",
                table: "plan_services",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Other");

            migrationBuilder.AddColumn<decimal>(
                name: "member_fixed",
                schema: "app",
                table: "plan_services",
                type: "numeric(19,2)",
                precision: 19,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "plan_benefits",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    amount_limit = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: true),
                    times = table.Column<int>(type: "integer", nullable: true),
                    every_months = table.Column<int>(type: "integer", nullable: true),
                    exclusions = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plan_benefits", x => x.id);
                    table.UniqueConstraint("AK_plan_benefits_plan_version_id_id", x => new { x.plan_version_id, x.id });
                    table.ForeignKey(
                        name: "FK_plan_benefits_plan_versions_plan_version_id",
                        column: x => x.plan_version_id,
                        principalSchema: "app",
                        principalTable: "plan_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "benefit_uses",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    benefit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    benefit_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    units = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    released_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_benefit_uses", x => x.id);
                    table.ForeignKey(
                        name: "FK_benefit_uses_claim_decision_lines_decision_line_id",
                        column: x => x.decision_line_id,
                        principalSchema: "app",
                        principalTable: "claim_decision_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_benefit_uses_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_benefit_uses_plan_benefits_benefit_id",
                        column: x => x.benefit_id,
                        principalSchema: "app",
                        principalTable: "plan_benefits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_plan_services_plan_version_id_benefit_id",
                schema: "app",
                table: "plan_services",
                columns: new[] { "plan_version_id", "benefit_id" });

            migrationBuilder.CreateIndex(
                name: "IX_benefit_uses_benefit_id",
                schema: "app",
                table: "benefit_uses",
                column: "benefit_id");

            migrationBuilder.CreateIndex(
                name: "IX_benefit_uses_claim_id",
                schema: "app",
                table: "benefit_uses",
                column: "claim_id");

            migrationBuilder.CreateIndex(
                name: "IX_benefit_uses_decision_line_id",
                schema: "app",
                table: "benefit_uses",
                column: "decision_line_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_benefit_uses_member_id_insurer_id_benefit_code",
                schema: "app",
                table: "benefit_uses",
                columns: new[] { "member_id", "insurer_id", "benefit_code" });

            migrationBuilder.CreateIndex(
                name: "IX_plan_benefits_plan_version_id_code",
                schema: "app",
                table: "plan_benefits",
                columns: new[] { "plan_version_id", "code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_plan_services_plan_benefits_plan_version_id_benefit_id",
                schema: "app",
                table: "plan_services",
                columns: new[] { "plan_version_id", "benefit_id" },
                principalSchema: "app",
                principalTable: "plan_benefits",
                principalColumns: new[] { "plan_version_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_plan_services_plan_benefits_plan_version_id_benefit_id",
                schema: "app",
                table: "plan_services");

            migrationBuilder.DropTable(
                name: "benefit_uses",
                schema: "app");

            migrationBuilder.DropTable(
                name: "plan_benefits",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "IX_plan_services_plan_version_id_benefit_id",
                schema: "app",
                table: "plan_services");

            migrationBuilder.DropColumn(
                name: "benefit_id",
                schema: "app",
                table: "plan_services");

            migrationBuilder.DropColumn(
                name: "category",
                schema: "app",
                table: "plan_services");

            migrationBuilder.DropColumn(
                name: "member_fixed",
                schema: "app",
                table: "plan_services");
        }
    }
}
