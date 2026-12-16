using Microsoft.EntityFrameworkCore;
using SanApp.Application.Common.Results;
using SanApp.Application.Vehicles;
using SanApp.Domain.Vehicles;
using SanApp.Infrastructure.Persistence;

namespace SanApp.Infrastructure.Vehicles;

public sealed class VehicleStatusSynchronizer(AppDbContext dbContext, IVehicleClock clock) : IVehicleStatusSynchronizer
{
    public async Task<OperationResult> SynchronizeAsync(CancellationToken cancellationToken = default)
    {
        var currentDate = clock.GetCurrentDate();
        var vehicles = await dbContext.Vehicles
            .Where(vehicle => !vehicle.IsDecommissioned)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var vehicle in vehicles)
        {
            vehicle.RefreshStatus(currentDate);
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success();
    }
}