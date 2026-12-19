using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetVehicleByIdQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IRepository<MedicalDevice> medicalDevices,
    IUnitOfWork unitOfWork,
    IVehicleStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetVehicleByIdQuery, OperationResult<VehicleDetailResult>>
{
    public async Task<OperationResult<VehicleDetailResult>> Handle(
        GetVehicleByIdQuery query,
        CancellationToken cancellationToken)
    {
        VehicleDetailResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesView, token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            if (query.VehicleId == Guid.Empty) return VehicleOperationErrors.InvalidVehicle("Die Fahrzeug-ID ist ungültig.");
            var vehicleId = new VehicleId(query.VehicleId);
            var vehicle = await vehicles.FirstOrDefaultAsync(new VehicleWithDetailsByIdSpecification(vehicleId), token)
                .ConfigureAwait(false);
            if (vehicle is null) return VehicleOperationErrors.NotFound();
            var devices = await medicalDevices.ListAsync(new MedicalDevicesByVehicleIdSpecification(vehicleId), token)
                .ConfigureAwait(false);
            result = new VehicleDetailResult(
                VehicleResult.From(vehicle),
                vehicle.MaintenanceRecords.Select(VehicleMaintenanceResult.From).ToArray(),
                vehicle.MileageReadings.Select(VehicleMileageResult.From).ToArray(),
                vehicle.TripRecords.Select(VehicleTripResult.From).ToArray(),
                devices.Select(MedicalDeviceResult.From).ToArray());
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<VehicleDetailResult>.Failure(new ResultError(
                    "Vehicles.DetailQueryFailed", "Die Fahrzeugdetails konnten nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<VehicleDetailResult>.Success(result)
            : OperationResult<VehicleDetailResult>.Failure(operation.Errors.ToArray());
    }
}