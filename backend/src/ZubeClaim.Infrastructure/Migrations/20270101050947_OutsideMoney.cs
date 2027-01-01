using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OutsideMoney : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "asked_at",
                schema: "app",
                table: "outside_records",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "refusal",
                schema: "app",
                table: "outside_records",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "outside_bills",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    creation_key = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    sent_on = table.Column<DateOnly>(type: "date", nullable: false),
                    noted_by = table.Column<Guid>(type: "uuid", nullable: false),
                    noted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    taken_back_by = table.Column<Guid>(type: "uuid", nullable: true),
                    taken_back_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    taken_back_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outside_bills", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_bills_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_outside_bills_outside_records_record_id",
                        column: x => x.record_id,
                        principalSchema: "app",
                        principalTable: "outside_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outside_payments",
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
                    bills = table.Column<int>(type: "integer", nullable: false),
                    noted_by = table.Column<Guid>(type: "uuid", nullable: false),
                    noted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    taken_back_by = table.Column<Guid>(type: "uuid", nullable: true),
                    taken_back_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    taken_back_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outside_payments", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_payments_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_outside_payments_outside_insurers_insurer_id",
                        column: x => x.insurer_id,
                        principalSchema: "app",
                        principalTable: "outside_insurers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outside_payment_parts",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bill_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outside_payment_parts", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_payment_parts_outside_bills_bill_id",
                        column: x => x.bill_id,
                        principalSchema: "app",
                        principalTable: "outside_bills",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_outside_payment_parts_outside_payments_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "app",
                        principalTable: "outside_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_outside_bills_provider_id_creation_key",
                schema: "app",
                table: "outside_bills",
                columns: new[] { "provider_id", "creation_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outside_bills_record_id",
                schema: "app",
                table: "outside_bills",
                column: "record_id",
                unique: true,
                filter: "taken_back_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_outside_payment_parts_bill_id",
                schema: "app",
                table: "outside_payment_parts",
                column: "bill_id");

            migrationBuilder.CreateIndex(
                name: "IX_outside_payment_parts_payment_id_bill_id",
                schema: "app",
                table: "outside_payment_parts",
                columns: new[] { "payment_id", "bill_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outside_payments_insurer_id",
                schema: "app",
                table: "outside_payments",
                column: "insurer_id");

            migrationBuilder.CreateIndex(
                name: "IX_outside_payments_provider_id_creation_key",
                schema: "app",
                table: "outside_payments",
                columns: new[] { "provider_id", "creation_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outside_payments_provider_id_insurer_id_amount",
                schema: "app",
                table: "outside_payments",
                columns: new[] { "provider_id", "insurer_id", "amount" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "outside_payment_parts",
                schema: "app");

            migrationBuilder.DropTable(
                name: "outside_bills",
                schema: "app");

            migrationBuilder.DropTable(
                name: "outside_payments",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "asked_at",
                schema: "app",
                table: "outside_records");

            migrationBuilder.DropColumn(
                name: "refusal",
                schema: "app",
                table: "outside_records");
        }
    }
}
