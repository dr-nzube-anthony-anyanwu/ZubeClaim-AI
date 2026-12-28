using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Settlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "accepted_at",
                schema: "app",
                table: "claims",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "needs_second_approval",
                schema: "app",
                table: "claim_decisions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "decision_confirmations",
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
                    table.PrimaryKey("PK_decision_confirmations", x => x.decision_id);
                    table.ForeignKey(
                        name: "FK_decision_confirmations_claim_decisions_decision_id",
                        column: x => x.decision_id,
                        principalSchema: "app",
                        principalTable: "claim_decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "insurer_settings",
                schema: "app",
                columns: table => new
                {
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    second_approval_above = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_insurer_settings", x => x.insurer_id);
                    table.ForeignKey(
                        name: "FK_insurer_settings_organizations_insurer_id",
                        column: x => x.insurer_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_runs",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    by = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    matched = table.Column<int>(type: "integer", nullable: false),
                    different = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reconciliation_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "settlements",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    prepared_by = table.Column<Guid>(type: "uuid", nullable: false),
                    prepared_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    authorized_by = table.Column<Guid>(type: "uuid", nullable: true),
                    authorized_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    reference = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settlements", x => x.id);
                    table.ForeignKey(
                        name: "FK_settlements_claim_decisions_decision_id",
                        column: x => x.decision_id,
                        principalSchema: "app",
                        principalTable: "claim_decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_settlements_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_settlements_settlements_reverses_id",
                        column: x => x.reverses_id,
                        principalSchema: "app",
                        principalTable: "settlements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ledger_entries",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    settlement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ledger_entries", x => x.id);
                    table.ForeignKey(
                        name: "FK_ledger_entries_settlements_settlement_id",
                        column: x => x.settlement_id,
                        principalSchema: "app",
                        principalTable: "settlements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ledger_entries_insurer_id_at",
                schema: "app",
                table: "ledger_entries",
                columns: new[] { "insurer_id", "at" });

            migrationBuilder.CreateIndex(
                name: "IX_ledger_entries_settlement_id_account",
                schema: "app",
                table: "ledger_entries",
                columns: new[] { "settlement_id", "account" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reconciliation_runs_insurer_id_at",
                schema: "app",
                table: "reconciliation_runs",
                columns: new[] { "insurer_id", "at" });

            migrationBuilder.CreateIndex(
                name: "IX_settlements_claim_id",
                schema: "app",
                table: "settlements",
                column: "claim_id");

            migrationBuilder.CreateIndex(
                name: "IX_settlements_insurer_id_prepared_at",
                schema: "app",
                table: "settlements",
                columns: new[] { "insurer_id", "prepared_at" });

            migrationBuilder.CreateIndex(
                name: "IX_settlements_reference",
                schema: "app",
                table: "settlements",
                column: "reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_settlements_one_payment",
                schema: "app",
                table: "settlements",
                column: "decision_id",
                unique: true,
                filter: "kind = 'Payment' AND state <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ux_settlements_one_reversal",
                schema: "app",
                table: "settlements",
                column: "reverses_id",
                unique: true,
                filter: "state <> 'Cancelled'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "decision_confirmations",
                schema: "app");

            migrationBuilder.DropTable(
                name: "insurer_settings",
                schema: "app");

            migrationBuilder.DropTable(
                name: "ledger_entries",
                schema: "app");

            migrationBuilder.DropTable(
                name: "reconciliation_runs",
                schema: "app");

            migrationBuilder.DropTable(
                name: "settlements",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "accepted_at",
                schema: "app",
                table: "claims");

            migrationBuilder.DropColumn(
                name: "needs_second_approval",
                schema: "app",
                table: "claim_decisions");
        }
    }
}
