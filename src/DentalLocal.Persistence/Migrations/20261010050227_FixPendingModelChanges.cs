using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLocal.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_backup_test_restore_at",
                schema: "dental",
                table: "maintenance_state",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_test_restore_at",
                schema: "dental",
                table: "backup_records",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "test_restore_succeeded",
                schema: "dental",
                table: "backup_records",
                type: "boolean",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_backup_test_restore_at",
                schema: "dental",
                table: "maintenance_state");

            migrationBuilder.DropColumn(
                name: "last_test_restore_at",
                schema: "dental",
                table: "backup_records");

            migrationBuilder.DropColumn(
                name: "test_restore_succeeded",
                schema: "dental",
                table: "backup_records");
        }
    }
}
