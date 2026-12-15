using Microsoft.EntityFrameworkCore;
using SanApp.Application.MedicalDevices;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.MedicalDevices;

public sealed class PostgresMedicalDeviceSynchronizationLock(AppDbContext dbContext) : IMedicalDeviceSynchronizationLock
{
    private const int MedicalDeviceStatusLockKey = 1_371_019_942;

    public async Task AcquireAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({MedicalDeviceStatusLockKey})",
            cancellationToken).ConfigureAwait(false);
    }
}