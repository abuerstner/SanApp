using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class GetVehicleTypeImageQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<VehicleType> vehicleTypes,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetVehicleTypeImageQuery, OperationResult<ImageFileResult>>
{
    public async Task<OperationResult<ImageFileResult>> Handle(
        GetVehicleTypeImageQuery query,
        CancellationToken cancellationToken)
    {
        ImageFileResult? image = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await EnsurePermissionAsync(token).ConfigureAwait(false);
            if (!permission.IsSuccess) return permission;
            if (query.VehicleTypeId == Guid.Empty) return ImageNotFound();

            var vehicleType = await vehicleTypes.FirstOrDefaultAsync(
                    new VehicleTypeByIdSpecification(new VehicleTypeId(query.VehicleTypeId)), token)
                .ConfigureAwait(false);
            if (vehicleType?.ImageData is not { Length: > 0 } content
                || vehicleType.ImageContentType is not { Length: > 0 } contentType)
            {
                return ImageNotFound();
            }

            image = new ImageFileResult(content.ToArray(), contentType);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        return operation.IsSuccess
            ? image is null
                ? OperationResult<ImageFileResult>.Failure(new ResultError(
                    "Vehicles.TypeImageQueryFailed", "Das Fahrzeugtypbild konnte nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<ImageFileResult>.Success(image)
            : OperationResult<ImageFileResult>.Failure(operation.Errors.ToArray());
    }

    private async Task<OperationResult> EnsurePermissionAsync(CancellationToken cancellationToken)
    {
        var view = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesView, cancellationToken)
            .ConfigureAwait(false);
        if (view.IsSuccess) return view;

        var manage = await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesManage, cancellationToken)
            .ConfigureAwait(false);
        if (manage.IsSuccess) return manage;

        return await authorization.EnsurePermissionAsync(PermissionCatalog.VehiclesConfigure, cancellationToken)
            .ConfigureAwait(false);
    }

    private static OperationResult ImageNotFound() => OperationResult.Failure(new ResultError(
        "Vehicles.TypeImageNotFound", "Das Fahrzeugtypbild wurde nicht gefunden.", ResultErrorType.NotFound));
}