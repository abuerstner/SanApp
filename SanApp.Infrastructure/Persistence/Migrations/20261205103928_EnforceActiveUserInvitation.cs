using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205103928_EnforceActiveUserInvitation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_UserInvitations_ProgramUserId",
            table: "UserInvitations",
            column: "ProgramUserId",
            unique: true,
            filter: "\"Status\" IN ('Pending', 'Sent', 'DeliveryFailed')");

        migrationBuilder.AddCheckConstraint(
            name: "CK_UserInvitations_Generation_Positive",
            table: "UserInvitations",
            sql: "\"Generation\" > 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UserInvitations_ProgramUserId",
            table: "UserInvitations");

        migrationBuilder.DropCheckConstraint(
            name: "CK_UserInvitations_Generation_Positive",
            table: "UserInvitations");
    }
}
