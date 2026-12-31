using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OutsideRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "outside_insurers",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outside_insurers", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_insurers_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outside_records",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    creation_key = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    initials = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    answer = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    way = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    answered_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reference = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    valid_until = table.Column<DateOnly>(type: "date", nullable: true),
                    services = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    checked_how = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    checked_by = table.Column<Guid>(type: "uuid", nullable: true),
                    spoke_to = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    spoke_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outside_records", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_records_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_outside_records_outside_insurers_insurer_id",
                        column: x => x.insurer_id,
                        principalSchema: "app",
                        principalTable: "outside_insurers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outside_events",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    record_version = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    how = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    spoke_to = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    spoke_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outside_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_events_outside_records_record_id",
                        column: x => x.record_id,
                        principalSchema: "app",
                        principalTable: "outside_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outside_files",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    record_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_outside_files", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_files_outside_records_record_id",
                        column: x => x.record_id,
                        principalSchema: "app",
                        principalTable: "outside_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outside_services",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    eye = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outside_services", x => x.id);
                    table.ForeignKey(
                        name: "FK_outside_services_outside_records_record_id",
                        column: x => x.record_id,
                        principalSchema: "app",
                        principalTable: "outside_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_outside_events_record_id_record_version",
                schema: "app",
                table: "outside_events",
                columns: new[] { "record_id", "record_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outside_files_record_id",
                schema: "app",
                table: "outside_files",
                column: "record_id");

            migrationBuilder.CreateIndex(
                name: "IX_outside_insurers_provider_id",
                schema: "app",
                table: "outside_insurers",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "IX_outside_records_insurer_id",
                schema: "app",
                table: "outside_records",
                column: "insurer_id");

            migrationBuilder.CreateIndex(
                name: "IX_outside_records_provider_id_creation_key",
                schema: "app",
                table: "outside_records",
                columns: new[] { "provider_id", "creation_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outside_records_provider_id_recorded_at",
                schema: "app",
                table: "outside_records",
                columns: new[] { "provider_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "IX_outside_services_record_id_position",
                schema: "app",
                table: "outside_services",
                columns: new[] { "record_id", "position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "outside_events",
                schema: "app");

            migrationBuilder.DropTable(
                name: "outside_files",
                schema: "app");

            migrationBuilder.DropTable(
                name: "outside_services",
                schema: "app");

            migrationBuilder.DropTable(
                name: "outside_records",
                schema: "app");

            migrationBuilder.DropTable(
                name: "outside_insurers",
                schema: "app");
        }
    }
}
