using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReceivedMoney : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "received_payments",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    creation_key = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    arrived_on = table.Column<DateOnly>(type: "date", nullable: false),
                    way = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    reference = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    claims = table.Column<int>(type: "integer", nullable: false),
                    noted_by = table.Column<Guid>(type: "uuid", nullable: false),
                    noted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    taken_back_by = table.Column<Guid>(type: "uuid", nullable: true),
                    taken_back_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    taken_back_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_received_payments", x => x.id);
                    table.ForeignKey(
                        name: "FK_received_payments_organizations_insurer_id",
                        column: x => x.insurer_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_received_payments_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "received_parts",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_received_parts", x => x.id);
                    table.ForeignKey(
                        name: "FK_received_parts_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_received_parts_received_payments_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "app",
                        principalTable: "received_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_received_parts_claim_id",
                schema: "app",
                table: "received_parts",
                column: "claim_id");

            migrationBuilder.CreateIndex(
                name: "IX_received_parts_payment_id_claim_id",
                schema: "app",
                table: "received_parts",
                columns: new[] { "payment_id", "claim_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_received_payments_insurer_id",
                schema: "app",
                table: "received_payments",
                column: "insurer_id");

            migrationBuilder.CreateIndex(
                name: "IX_received_payments_provider_id_creation_key",
                schema: "app",
                table: "received_payments",
                columns: new[] { "provider_id", "creation_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_received_payments_provider_id_insurer_id_amount",
                schema: "app",
                table: "received_payments",
                columns: new[] { "provider_id", "insurer_id", "amount" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "received_parts",
                schema: "app");

            migrationBuilder.DropTable(
                name: "received_payments",
                schema: "app");
        }
    }
}
