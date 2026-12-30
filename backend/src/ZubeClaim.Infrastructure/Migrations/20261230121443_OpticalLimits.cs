using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZubeClaim.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OpticalLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_authorization_lines_authorization_id_service_code",
                schema: "app",
                table: "authorization_lines");

            migrationBuilder.AddColumn<bool>(
                name: "asks_eye",
                schema: "app",
                table: "plan_services",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "part",
                schema: "app",
                table: "plan_services",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string[]>(
                name: "continues",
                schema: "app",
                table: "plan_benefits",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "counting",
                schema: "app",
                table: "plan_benefits",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Pieces");

            migrationBuilder.AddColumn<DateOnly>(
                name: "counts_from",
                schema: "app",
                table: "plan_benefits",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_larger",
                schema: "app",
                table: "plan_benefits",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "larger_id",
                schema: "app",
                table: "plan_benefits",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "money_months",
                schema: "app",
                table: "plan_benefits",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "eye",
                schema: "app",
                table: "claim_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "NotStated");

            migrationBuilder.AddColumn<int>(
                name: "frames",
                schema: "app",
                table: "benefit_uses",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "larger_id",
                schema: "app",
                table: "benefit_uses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "lenses",
                schema: "app",
                table: "benefit_uses",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "eye",
                schema: "app",
                table: "authorization_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "NotStated");

            migrationBuilder.AddColumn<int>(
                name: "frames",
                schema: "app",
                table: "authorization_holds",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "larger_id",
                schema: "app",
                table: "authorization_holds",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "lenses",
                schema: "app",
                table: "authorization_holds",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_plan_benefits_plan_version_id_larger_id",
                schema: "app",
                table: "plan_benefits",
                columns: new[] { "plan_version_id", "larger_id" });

            migrationBuilder.CreateIndex(
                name: "IX_benefit_uses_larger_id",
                schema: "app",
                table: "benefit_uses",
                column: "larger_id");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_lines_authorization_id_service_code_eye",
                schema: "app",
                table: "authorization_lines",
                columns: new[] { "authorization_id", "service_code", "eye" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_authorization_holds_larger_id",
                schema: "app",
                table: "authorization_holds",
                column: "larger_id");

            migrationBuilder.AddForeignKey(
                name: "FK_authorization_holds_plan_benefits_larger_id",
                schema: "app",
                table: "authorization_holds",
                column: "larger_id",
                principalSchema: "app",
                principalTable: "plan_benefits",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_benefit_uses_plan_benefits_larger_id",
                schema: "app",
                table: "benefit_uses",
                column: "larger_id",
                principalSchema: "app",
                principalTable: "plan_benefits",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_plan_benefits_plan_benefits_plan_version_id_larger_id",
                schema: "app",
                table: "plan_benefits",
                columns: new[] { "plan_version_id", "larger_id" },
                principalSchema: "app",
                principalTable: "plan_benefits",
                principalColumns: new[] { "plan_version_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_authorization_holds_plan_benefits_larger_id",
                schema: "app",
                table: "authorization_holds");

            migrationBuilder.DropForeignKey(
                name: "FK_benefit_uses_plan_benefits_larger_id",
                schema: "app",
                table: "benefit_uses");

            migrationBuilder.DropForeignKey(
                name: "FK_plan_benefits_plan_benefits_plan_version_id_larger_id",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropIndex(
                name: "IX_plan_benefits_plan_version_id_larger_id",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropIndex(
                name: "IX_benefit_uses_larger_id",
                schema: "app",
                table: "benefit_uses");

            migrationBuilder.DropIndex(
                name: "IX_authorization_lines_authorization_id_service_code_eye",
                schema: "app",
                table: "authorization_lines");

            migrationBuilder.DropIndex(
                name: "IX_authorization_holds_larger_id",
                schema: "app",
                table: "authorization_holds");

            migrationBuilder.DropColumn(
                name: "asks_eye",
                schema: "app",
                table: "plan_services");

            migrationBuilder.DropColumn(
                name: "part",
                schema: "app",
                table: "plan_services");

            migrationBuilder.DropColumn(
                name: "continues",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropColumn(
                name: "counting",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropColumn(
                name: "counts_from",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropColumn(
                name: "is_larger",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropColumn(
                name: "larger_id",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropColumn(
                name: "money_months",
                schema: "app",
                table: "plan_benefits");

            migrationBuilder.DropColumn(
                name: "eye",
                schema: "app",
                table: "claim_lines");

            migrationBuilder.DropColumn(
                name: "frames",
                schema: "app",
                table: "benefit_uses");

            migrationBuilder.DropColumn(
                name: "larger_id",
                schema: "app",
                table: "benefit_uses");

            migrationBuilder.DropColumn(
                name: "lenses",
                schema: "app",
                table: "benefit_uses");

            migrationBuilder.DropColumn(
                name: "eye",
                schema: "app",
                table: "authorization_lines");

            migrationBuilder.DropColumn(
                name: "frames",
                schema: "app",
                table: "authorization_holds");

            migrationBuilder.DropColumn(
                name: "larger_id",
                schema: "app",
                table: "authorization_holds");

            migrationBuilder.DropColumn(
                name: "lenses",
                schema: "app",
                table: "authorization_holds");

            migrationBuilder.CreateIndex(
                name: "IX_authorization_lines_authorization_id_service_code",
                schema: "app",
                table: "authorization_lines",
                columns: new[] { "authorization_id", "service_code" },
                unique: true);
        }
    }
}
