using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ClinicDuties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "duties",
                schema: "app",
                table: "staff_memberships",
                type: "integer",
                maxLength: 40,
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "duties",
                schema: "app",
                table: "invitations",
                type: "integer",
                maxLength: 40,
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "work_tasks",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    taken_by = table.Column<Guid>(type: "uuid", nullable: false),
                    taken_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_tasks", x => x.id);
                    table.ForeignKey(
                        name: "FK_work_tasks_organizations_provider_id",
                        column: x => x.provider_id,
                        principalSchema: "app",
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_tasks_users_taken_by",
                        column: x => x.taken_by,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_work_tasks_provider_id_kind_subject_id",
                schema: "app",
                table: "work_tasks",
                columns: new[] { "provider_id", "kind", "subject_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_tasks_taken_by",
                schema: "app",
                table: "work_tasks",
                column: "taken_by");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_tasks",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "duties",
                schema: "app",
                table: "staff_memberships");

            migrationBuilder.DropColumn(
                name: "duties",
                schema: "app",
                table: "invitations");
        }
    }
}
