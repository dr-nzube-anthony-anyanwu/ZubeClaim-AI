using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Portals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "by_member",
                schema: "app",
                table: "claim_events",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "detail",
                schema: "app",
                table: "audit_events",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "member_invitations",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    insurer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                    invited_by = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_member_invitations", x => x.id);
                    table.ForeignKey(
                        name: "FK_member_invitations_insured_members_member_id",
                        column: x => x.member_id,
                        principalSchema: "app",
                        principalTable: "insured_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_insured_members_insurer_id_user_id",
                schema: "app",
                table: "insured_members",
                columns: new[] { "insurer_id", "user_id" },
                unique: true,
                filter: "user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_member_invitations_insurer_id",
                schema: "app",
                table: "member_invitations",
                column: "insurer_id");

            migrationBuilder.CreateIndex(
                name: "IX_member_invitations_member_id_created_at",
                schema: "app",
                table: "member_invitations",
                columns: new[] { "member_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_member_invitations_token_hash",
                schema: "app",
                table: "member_invitations",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "member_invitations",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "IX_insured_members_insurer_id_user_id",
                schema: "app",
                table: "insured_members");

            migrationBuilder.DropColumn(
                name: "by_member",
                schema: "app",
                table: "claim_events");

            migrationBuilder.DropColumn(
                name: "detail",
                schema: "app",
                table: "audit_events");
        }
    }
}
