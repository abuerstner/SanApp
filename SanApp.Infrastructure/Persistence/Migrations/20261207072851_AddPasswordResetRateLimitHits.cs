using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261207072851_AddPasswordResetRateLimitHits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PasswordResetRateLimitHits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PasswordResetRateLimitHits", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PasswordResetRateLimitHits_Fingerprint_OccurredAtUtc",
            table: "PasswordResetRateLimitHits",
            columns: new[] { "Fingerprint", "OccurredAtUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PasswordResetRateLimitHits");
    }
}
