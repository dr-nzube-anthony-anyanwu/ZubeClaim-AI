using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Assistants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "model_calls",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    route = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    input_tokens = table.Column<int>(type: "integer", nullable: true),
                    output_tokens = table.Column<int>(type: "integer", nullable: true),
                    reserved_usd = table.Column<decimal>(type: "numeric(12,8)", precision: 12, scale: 8, nullable: false),
                    cost_usd = table.Column<decimal>(type: "numeric(12,8)", precision: 12, scale: 8, nullable: true),
                    milliseconds = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_model_calls", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "summary_jobs",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    not_before = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    lease = table.Column<Guid>(type: "uuid", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    checkpoint_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    checkpoint = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_summary_jobs", x => x.id);
                    table.ForeignKey(
                        name: "FK_summary_jobs_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_summaries",
                schema: "app",
                columns: table => new
                {
                    job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    route = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    why_built_in = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    facts = table.Column<string>(type: "jsonb", nullable: false),
                    sentences = table.Column<string>(type: "jsonb", nullable: false),
                    cost_usd = table.Column<decimal>(type: "numeric(12,8)", precision: 12, scale: 8, nullable: false),
                    milliseconds = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_summaries", x => x.job_id);
                    table.ForeignKey(
                        name: "FK_claim_summaries_summary_jobs_job_id",
                        column: x => x.job_id,
                        principalSchema: "app",
                        principalTable: "summary_jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_claim_summaries_claim_id_created_at",
                schema: "app",
                table: "claim_summaries",
                columns: new[] { "claim_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_model_calls_at",
                schema: "app",
                table: "model_calls",
                column: "at");

            migrationBuilder.CreateIndex(
                name: "IX_summary_jobs_claim_id_created_at",
                schema: "app",
                table: "summary_jobs",
                columns: new[] { "claim_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_summary_jobs_open",
                schema: "app",
                table: "summary_jobs",
                column: "claim_id",
                unique: true,
                filter: "state IN ('Waiting', 'Running')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "claim_summaries",
                schema: "app");

            migrationBuilder.DropTable(
                name: "model_calls",
                schema: "app");

            migrationBuilder.DropTable(
                name: "summary_jobs",
                schema: "app");
        }
    }
}
