using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Intelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "claim_checks",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    not_before = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    lease = table.Column<Guid>(type: "uuid", nullable: true),
                    lease_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_checks", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_checks_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "claim_hints",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    strength = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    detail = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    related_claim_id = table.Column<Guid>(type: "uuid", nullable: true),
                    rule_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claim_hints", x => x.id);
                    table.ForeignKey(
                        name: "FK_claim_hints_claims_claim_id",
                        column: x => x.claim_id,
                        principalSchema: "app",
                        principalTable: "claims",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "document_readings",
                schema: "app",
                columns: table => new
                {
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    pages = table.Column<int>(type: "integer", nullable: false),
                    used_ocr = table.Column<bool>(type: "boolean", nullable: false),
                    reader_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_document_readings", x => x.document_id);
                    table.ForeignKey(
                        name: "FK_document_readings_claim_documents_document_id",
                        column: x => x.document_id,
                        principalSchema: "app",
                        principalTable: "claim_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "hint_reviews",
                schema: "app",
                columns: table => new
                {
                    hint_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_useful = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    by = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hint_reviews", x => x.hint_id);
                    table.ForeignKey(
                        name: "FK_hint_reviews_claim_hints_hint_id",
                        column: x => x.hint_id,
                        principalSchema: "app",
                        principalTable: "claim_hints",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reading_values",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: true),
                    page = table.Column<int>(type: "integer", nullable: true),
                    quote = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    confidence = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reading_values", x => x.id);
                    table.ForeignKey(
                        name: "FK_reading_values_document_readings_document_id",
                        column: x => x.document_id,
                        principalSchema: "app",
                        principalTable: "document_readings",
                        principalColumn: "document_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reading_corrections",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    value_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    by = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reading_corrections", x => x.id);
                    table.ForeignKey(
                        name: "FK_reading_corrections_reading_values_value_id",
                        column: x => x.value_id,
                        principalSchema: "app",
                        principalTable: "reading_values",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_claim_checks_claim_id_revision",
                schema: "app",
                table: "claim_checks",
                columns: new[] { "claim_id", "revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_claim_checks_not_before",
                schema: "app",
                table: "claim_checks",
                column: "not_before",
                filter: "state IN ('Waiting', 'Running')");

            migrationBuilder.CreateIndex(
                name: "IX_claim_hints_claim_id_revision_kind",
                schema: "app",
                table: "claim_hints",
                columns: new[] { "claim_id", "revision", "kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_claim_hints_insurer_id_created_at",
                schema: "app",
                table: "claim_hints",
                columns: new[] { "insurer_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_document_readings_claim_id",
                schema: "app",
                table: "document_readings",
                column: "claim_id");

            migrationBuilder.CreateIndex(
                name: "IX_reading_corrections_value_id_at",
                schema: "app",
                table: "reading_corrections",
                columns: new[] { "value_id", "at" });

            migrationBuilder.CreateIndex(
                name: "IX_reading_values_document_id_position",
                schema: "app",
                table: "reading_values",
                columns: new[] { "document_id", "position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "claim_checks",
                schema: "app");

            migrationBuilder.DropTable(
                name: "hint_reviews",
                schema: "app");

            migrationBuilder.DropTable(
                name: "reading_corrections",
                schema: "app");

            migrationBuilder.DropTable(
                name: "claim_hints",
                schema: "app");

            migrationBuilder.DropTable(
                name: "reading_values",
                schema: "app");

            migrationBuilder.DropTable(
                name: "document_readings",
                schema: "app");
        }
    }
}
