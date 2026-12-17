using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Vehicles;
using SanApp.Domain.MedicalDevices;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDevicesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork,
    IMedicalDeviceStatusSynchronizer statusSynchronizer)
    : IQueryHandler<GetMedicalDevicesQuery, OperationResult<MedicalDeviceListResult>>
{
    public async Task<OperationResult<MedicalDeviceListResult>> Handle(
        GetMedicalDevicesQuery query,
        CancellationToken cancellationToken)
    {
        MedicalDeviceListResult? deviceList = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesView, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            var synchronization = await statusSynchronizer.SynchronizeAsync(token).ConfigureAwait(false);
            if (!synchronization.IsSuccess)
            {
                return synchronization;
            }

            var specification = new MedicalDevicesFilterSpecification(
                query.SearchText,
                query.Status,
                query.CategoryId,
                query.Location,
                query.SortBy,
                query.Descending,
                query.PageNumber,
                query.PageSize);
            var totalCount = await devices.CountAsync(specification, token).ConfigureAwait(false);
            var matches = await devices.ListAsync(specification, token).ConfigureAwait(false);
            var vehicleLabels = new Dictionary<Guid, string?>();
            var deviceResults = new List<MedicalDeviceResult>(matches.Count);
            foreach (var device in matches)
            {
                var result = MedicalDeviceResult.From(device);
                if (device.LocationOrAssignment.Type == DeviceAssignmentType.Vehicle
                    && Guid.TryParse(device.LocationOrAssignment.Reference, out var vehicleId)
                    && vehicleId != Guid.Empty)
                {
                    if (!vehicleLabels.TryGetValue(vehicleId, out var vehicleLabel))
                    {
                        var vehicle = await vehicles.FirstOrDefaultAsync(
                            new VehicleByIdSpecification(new VehicleId(vehicleId)), token).ConfigureAwait(false);
                        vehicleLabel = vehicle is null
                            ? null
                            : $"{vehicle.RadioCallSign} – {vehicle.LicensePlate}";
                        vehicleLabels.Add(vehicleId, vehicleLabel);
                    }

                    if (vehicleLabel is not null)
                    {
                        result = result with { LocationLabel = vehicleLabel };
                    }
                }

                deviceResults.Add(result);
            }

            deviceList = new MedicalDeviceListResult(
                deviceResults,
                totalCount,
                query.PageNumber,
                query.PageSize);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceListResult>.Failure(operation.Errors.ToArray());
        }

        return deviceList is null
            ? OperationResult<MedicalDeviceListResult>.Failure(new ResultError(
                "MedicalDevices.QueryFailed", "Die Geräteliste konnte nicht geladen werden.", ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceListResult>.Success(deviceList);
    }
}