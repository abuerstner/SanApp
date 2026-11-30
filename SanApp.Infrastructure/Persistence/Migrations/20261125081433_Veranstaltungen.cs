using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261125081433_Veranstaltungen : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RequestFingerprint",
            table: "CreationOperations",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Veranstaltungen",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Startzeitpunkt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Endzeitpunkt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Ort = table.Column<string>(type: "text", nullable: false),
                Auftraggeber = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Veranstaltungen", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Veranstaltungen");

        migrationBuilder.DropColumn(
            name: "RequestFingerprint",
            table: "CreationOperations");
    }
}
