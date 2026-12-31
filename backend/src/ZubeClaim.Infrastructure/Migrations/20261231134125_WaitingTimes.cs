using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WaitingTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "answer_hours",
                schema: "app",
                table: "insurer_settings",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "late_days",
                schema: "app",
                table: "insurer_settings",
                type: "integer",
                nullable: false,
                defaultValue: 14);

            migrationBuilder.AddColumn<int>(
                name: "answer_hours",
                schema: "app",
                table: "authorizations",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "authorization_files",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_authorization_files", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorization_files_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "authorization_withdrawals",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    needs_second_person = table.Column<bool>(type: "boolean", nullable: false),
                    asked_by = table.Column<Guid>(type: "uuid", nullable: false),
                    asked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    agreed = table.Column<bool>(type: "boolean", nullable: true),
                    answered_by = table.Column<Guid>(type: "uuid", nullable: true),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorization_withdrawals", x => x.id);
                    table.ForeignKey(
                        name: "FK_authorization_withdrawals_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "treatment_notes",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    treated_on = table.Column<DateOnly>(type: "date", nullable: false),
                    noted_by = table.Column<Guid>(type: "uuid", nullable: false),
                    noted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_by = table.Column<Guid>(type: "uuid", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_treatment_notes", x => x.id);
                    table.ForeignKey(
                        name: "FK_treatment_notes_authorizations_authorization_id",
                        column: x => x.authorization_id,
                        principalSchema: "app",
                        principalTable: "authorizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_authorization_files_authorization_id",
                schema: "app",
                table: "authorization_files",
                column: "authorization_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_withdrawals_authorization_id",
                schema: "app",
                table: "authorization_withdrawals",
                column: "authorization_id",
                unique: true,
                filter: "needs_second_person AND agreed IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_treatment_notes_authorization_id",
                schema: "app",
                table: "treatment_notes",
                column: "authorization_id",
                unique: true,
                filter: "revoked_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "authorization_files",
                schema: "app");

            migrationBuilder.DropTable(
                name: "authorization_withdrawals",
                schema: "app");

            migrationBuilder.DropTable(
                name: "treatment_notes",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "answer_hours",
                schema: "app",
                table: "insurer_settings");

            migrationBuilder.DropColumn(
                name: "late_days",
                schema: "app",
                table: "insurer_settings");

            migrationBuilder.DropColumn(
                name: "answer_hours",
                schema: "app",
                table: "authorizations");
        }
    }
}
