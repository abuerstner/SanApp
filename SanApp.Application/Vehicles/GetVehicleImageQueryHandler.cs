using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetVehicleImageQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Vehicle> vehicles,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetVehicleImageQuery, OperationResult<ImageFileResult>>
{
    public async Task<OperationResult<ImageFileResult>> Handle(
        GetVehicleImageQuery query,
        CancellationToken cancellationToken)
    {
        ImageFileResult? image = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesView, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (query.VehicleId == Guid.Empty)
            {
                return OperationResult.Failure(new ResultError(
                    "Vehicles.ImageNotFound", "Das Fahrzeugbild wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            var vehicle = await vehicles.FirstOrDefaultAsync(
                    new VehicleByIdSpecification(new VehicleId(query.VehicleId)), token)
                .ConfigureAwait(false);
            if (vehicle?.ImageData is not { Length: > 0 } content
                || vehicle.ImageContentType is not { Length: > 0 } contentType)
            {
                return OperationResult.Failure(new ResultError(
                    "Vehicles.ImageNotFound", "Das Fahrzeugbild wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            image = new ImageFileResult(content.ToArray(), contentType);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        return operation.IsSuccess
            ? image is null
                ? OperationResult<ImageFileResult>.Failure(new ResultError(
                    "Vehicles.ImageQueryFailed", "Das Fahrzeugbild konnte nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<ImageFileResult>.Success(image)
            : OperationResult<ImageFileResult>.Failure(operation.Errors.ToArray());
    }
}