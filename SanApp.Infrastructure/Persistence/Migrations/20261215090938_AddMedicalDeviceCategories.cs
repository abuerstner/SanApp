using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261215090938_AddMedicalDeviceCategories : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MedicalDeviceCategories",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NormalizedName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicalDeviceCategories", x => x.Id);
            });

        migrationBuilder.Sql("""
            INSERT INTO "MedicalDeviceCategories" ("Id", "Name", "NormalizedName", "IsActive")
            SELECT gen_random_uuid(), MIN("Category"), "NormalizedCategory", TRUE
            FROM "MedicalDevices"
            GROUP BY "NormalizedCategory";
            """);

        migrationBuilder.AddColumn<Guid>(
            name: "CategoryId",
            table: "MedicalDevices",
            type: "uuid",
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE "MedicalDevices" AS device
            SET "CategoryId" = category."Id"
            FROM "MedicalDeviceCategories" AS category
            WHERE category."NormalizedName" = device."NormalizedCategory";
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "CategoryId",
            table: "MedicalDevices",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.DropColumn(
            name: "Category",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "NormalizedCategory",
            table: "MedicalDevices");

        migrationBuilder.CreateIndex(
            name: "IX_MedicalDevices_CategoryId",
            table: "MedicalDevices",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_MedicalDeviceCategories_NormalizedName",
            table: "MedicalDeviceCategories",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_MedicalDevices_MedicalDeviceCategories_CategoryId",
            table: "MedicalDevices",
            column: "CategoryId",
            principalTable: "MedicalDeviceCategories",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Category",
            table: "MedicalDevices",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "NormalizedCategory",
            table: "MedicalDevices",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql("""
            UPDATE "MedicalDevices" AS device
            SET "Category" = category."Name",
                "NormalizedCategory" = category."NormalizedName"
            FROM "MedicalDeviceCategories" AS category
            WHERE category."Id" = device."CategoryId";
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_MedicalDevices_MedicalDeviceCategories_CategoryId",
            table: "MedicalDevices");

        migrationBuilder.DropTable(
            name: "MedicalDeviceCategories");

        migrationBuilder.DropIndex(
            name: "IX_MedicalDevices_CategoryId",
            table: "MedicalDevices");

        migrationBuilder.DropColumn(
            name: "CategoryId",
            table: "MedicalDevices");

    }
}
