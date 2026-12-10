using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205104616_EnforceProgramUserRoleRelationships : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_ProgramUserRoles_AssignedByUserId",
            table: "ProgramUserRoles",
            column: "AssignedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ProgramUserRoles_RoleId",
            table: "ProgramUserRoles",
            column: "RoleId");

        migrationBuilder.AddForeignKey(
            name: "FK_ProgramUserRoles_ProgramUsers_AssignedByUserId",
            table: "ProgramUserRoles",
            column: "AssignedByUserId",
            principalTable: "ProgramUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_ProgramUserRoles_ProgramUsers_ProgramUserId",
            table: "ProgramUserRoles",
            column: "ProgramUserId",
            principalTable: "ProgramUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_ProgramUserRoles_Roles_RoleId",
            table: "ProgramUserRoles",
            column: "RoleId",
            principalTable: "Roles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_ProgramUserRoles_ProgramUsers_AssignedByUserId",
            table: "ProgramUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_ProgramUserRoles_ProgramUsers_ProgramUserId",
            table: "ProgramUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_ProgramUserRoles_Roles_RoleId",
            table: "ProgramUserRoles");

        migrationBuilder.DropIndex(
            name: "IX_ProgramUserRoles_AssignedByUserId",
            table: "ProgramUserRoles");

        migrationBuilder.DropIndex(
            name: "IX_ProgramUserRoles_RoleId",
            table: "ProgramUserRoles");
    }
}
