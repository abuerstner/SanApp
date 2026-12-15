using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SanApp.Application.MedicalDevices;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.MedicalDevices;

public sealed class PostgresMedicalDeviceInventoryNumberGenerator(AppDbContext dbContext)
    : IMedicalDeviceInventoryNumberGenerator
{
    public async Task<string> GenerateNextAsync(CancellationToken cancellationToken = default)
    {
        var nextNumber = await dbContext.Database.SqlQueryRaw<long>(
                "SELECT nextval('\"MedicalDeviceInventoryNumberSequence\"') AS \"Value\"")
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);

        return string.Create(CultureInfo.InvariantCulture, $"MED-{nextNumber:D6}");
    }
}