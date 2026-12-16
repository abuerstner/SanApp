using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetDueOrOverdueVehiclesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IRepository<VehicleSettings> settingsRepository,
    IUnitOfWork unitOfWork,
    IVehicleClock clock,
    IVehicleStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetDueOrOverdueVehiclesQuery, OperationResult<DueVehiclesNotificationResult>>
{
    public async Task<OperationResult<DueVehiclesNotificationResult>> Handle(
        GetDueOrOverdueVehiclesQuery query,
        CancellationToken cancellationToken)
    {
        DueVehiclesNotificationResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesNotifications, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess) return synchronization;
            var settings = await settingsRepository.FirstOrDefaultAsync(new VehicleSettingsByIdSpecification(1), token)
                .ConfigureAwait(false);
            if (settings is null) return VehicleOperationErrors.SettingsUnavailable();
            var currentDate = clock.GetCurrentDate();
            var matches = await vehicles.ListAsync(
                    new DueOrOverdueVehiclesSpecification(currentDate, settings.WarningMonths), token)
                .ConfigureAwait(false);
            result = new DueVehiclesNotificationResult(matches.Select(vehicle =>
                new DueVehicleNotificationResult(
                    vehicle.Id.Value,
                    vehicle.LicensePlate,
                    vehicle.RadioCallSign,
                    vehicle.Status,
                    vehicle.NextTechnicalInspectionDueDate,
                    vehicle.NextMaintenanceDueDate,
                    vehicle.NextTechnicalInspectionDueDate <= currentDate
                        || vehicle.NextMaintenanceDueDate is { } maintenanceDueDate && maintenanceDueDate <= currentDate))
                .ToArray());
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<DueVehiclesNotificationResult>.Failure(new ResultError(
                    "Vehicles.DueQueryFailed", "Die Fahrzeugfälligkeiten konnten nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<DueVehiclesNotificationResult>.Success(result)
            : OperationResult<DueVehiclesNotificationResult>.Failure(operation.Errors.ToArray());
    }
}