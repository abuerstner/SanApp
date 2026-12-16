using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetVehicleWarningSettingsQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<VehicleSettings> settingsRepository,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetVehicleWarningSettingsQuery, OperationResult<VehicleWarningSettingsResult>>
{
    public async Task<OperationResult<VehicleWarningSettingsResult>> Handle(
        GetVehicleWarningSettingsQuery query,
        CancellationToken cancellationToken)
    {
        VehicleWarningSettingsResult? result = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesConfigure, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            var settings = await settingsRepository.FirstOrDefaultAsync(new VehicleSettingsByIdSpecification(1), token)
                .ConfigureAwait(false);
            if (settings is null) return VehicleOperationErrors.SettingsUnavailable();
            result = new VehicleWarningSettingsResult(settings.WarningMonths);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);
        return operation.IsSuccess
            ? result is null
                ? OperationResult<VehicleWarningSettingsResult>.Failure(new ResultError(
                    "Vehicles.WarningSettingsQueryFailed", "Die Fahrzeugeinstellungen konnten nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<VehicleWarningSettingsResult>.Success(result)
            : OperationResult<VehicleWarningSettingsResult>.Failure(operation.Errors.ToArray());
    }
}