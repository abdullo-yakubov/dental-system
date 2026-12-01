using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLocal.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class A_AddAuditLogUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                schema: "dental",
                table: "audit_log",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_user_id",
                schema: "dental",
                table: "audit_log",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_audit_log_users_user_id",
                schema: "dental",
                table: "audit_log",
                column: "user_id",
                principalSchema: "dental",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_audit_log_users_user_id",
                schema: "dental",
                table: "audit_log");

            migrationBuilder.DropIndex(
                name: "ix_audit_log_user_id",
                schema: "dental",
                table: "audit_log");

            migrationBuilder.DropColumn(
                name: "user_id",
                schema: "dental",
                table: "audit_log");
        }
    }
}
