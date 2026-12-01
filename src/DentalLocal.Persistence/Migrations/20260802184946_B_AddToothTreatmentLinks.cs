using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLocal.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class B_AddToothTreatmentLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "procedure_id",
                schema: "dental",
                table: "tooth_surface_history",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "treatment_plan_item_id",
                schema: "dental",
                table: "tooth_surface_history",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "notifications",
                schema: "dental",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<short>(type: "smallint", nullable: false),
                    severity = table.Column<short>(type: "smallint", nullable: false),
                    message_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    message_params_json = table.Column<string>(type: "text", nullable: true),
                    related_entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    related_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_read = table.Column<bool>(type: "boolean", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "procedure_material_norms",
                schema: "dental",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    procedure_id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity_per_unit = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_procedure_material_norms", x => x.id);
                    table.ForeignKey(
                        name: "fk_procedure_material_norms_material_material_id",
                        column: x => x.material_id,
                        principalSchema: "dental",
                        principalTable: "materials",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_procedure_material_norms_procedures_procedure_id",
                        column: x => x.procedure_id,
                        principalSchema: "dental",
                        principalTable: "procedures",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "users",
                schema: "dental",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    full_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    role = table.Column<int>(type: "integer", nullable: false),
                    pin_hash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tooth_surface_history_procedure_id",
                schema: "dental",
                table: "tooth_surface_history",
                column: "procedure_id");

            migrationBuilder.CreateIndex(
                name: "ix_tooth_surface_history_treatment_plan_item_id",
                schema: "dental",
                table: "tooth_surface_history",
                column: "treatment_plan_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_created_at",
                schema: "dental",
                table: "notifications",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_is_read",
                schema: "dental",
                table: "notifications",
                column: "is_read");

            migrationBuilder.CreateIndex(
                name: "ix_procedure_material_norms_material_id",
                schema: "dental",
                table: "procedure_material_norms",
                column: "material_id");

            migrationBuilder.CreateIndex(
                name: "ix_procedure_material_norms_procedure_id_material_id",
                schema: "dental",
                table: "procedure_material_norms",
                columns: new[] { "procedure_id", "material_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_is_archived",
                schema: "dental",
                table: "users",
                column: "is_archived");

            migrationBuilder.AddForeignKey(
                name: "fk_tooth_surface_history_procedures_procedure_id",
                schema: "dental",
                table: "tooth_surface_history",
                column: "procedure_id",
                principalSchema: "dental",
                principalTable: "procedures",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tooth_surface_history_treatment_plan_items_treatment_plan_i",
                schema: "dental",
                table: "tooth_surface_history",
                column: "treatment_plan_item_id",
                principalSchema: "dental",
                principalTable: "treatment_plan_items",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_tooth_surface_history_procedures_procedure_id",
                schema: "dental",
                table: "tooth_surface_history");

            migrationBuilder.DropForeignKey(
                name: "fk_tooth_surface_history_treatment_plan_items_treatment_plan_i",
                schema: "dental",
                table: "tooth_surface_history");

            migrationBuilder.DropTable(
                name: "notifications",
                schema: "dental");

            migrationBuilder.DropTable(
                name: "procedure_material_norms",
                schema: "dental");

            migrationBuilder.DropTable(
                name: "users",
                schema: "dental");

            migrationBuilder.DropIndex(
                name: "ix_tooth_surface_history_procedure_id",
                schema: "dental",
                table: "tooth_surface_history");

            migrationBuilder.DropIndex(
                name: "ix_tooth_surface_history_treatment_plan_item_id",
                schema: "dental",
                table: "tooth_surface_history");

            migrationBuilder.DropColumn(
                name: "procedure_id",
                schema: "dental",
                table: "tooth_surface_history");

            migrationBuilder.DropColumn(
                name: "treatment_plan_item_id",
                schema: "dental",
                table: "tooth_surface_history");
        }
    }
}
