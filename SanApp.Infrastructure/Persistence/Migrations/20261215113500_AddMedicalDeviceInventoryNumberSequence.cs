using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SanApp.Infrastructure.Persistence;

#nullable disable

namespace SanApp.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261215113500_AddMedicalDeviceInventoryNumberSequence")]
public partial class _20261215113500_AddMedicalDeviceInventoryNumberSequence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE SEQUENCE \"MedicalDeviceInventoryNumberSequence\" AS bigint;");
        migrationBuilder.Sql("""
            SELECT setval(
                '"MedicalDeviceInventoryNumberSequence"',
                COALESCE(MAX(SUBSTRING("NormalizedInventoryNumber" FROM '^MED-([0-9]{1,18})$')::bigint), 0) + 1,
                false)
            FROM "MedicalDevices";
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP SEQUENCE \"MedicalDeviceInventoryNumberSequence\";");
    }
}