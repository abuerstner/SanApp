using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceImageQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDevice> devices,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetMedicalDeviceImageQuery, OperationResult<ImageFileResult>>
{
    public async Task<OperationResult<ImageFileResult>> Handle(
        GetMedicalDeviceImageQuery query,
        CancellationToken cancellationToken)
    {
        ImageFileResult? image = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesView, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (query.MedicalDeviceId == Guid.Empty)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.ImageNotFound", "Das Gerätebild wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            var device = await devices.FirstOrDefaultAsync(
                    new MedicalDeviceByIdSpecification(new MedicalDeviceId(query.MedicalDeviceId)), token)
                .ConfigureAwait(false);
            if (device?.ImageData is not { Length: > 0 } content
                || device.ImageContentType is not { Length: > 0 } contentType)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.ImageNotFound", "Das Gerätebild wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            image = new ImageFileResult(content.ToArray(), contentType);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        return operation.IsSuccess
            ? image is null
                ? OperationResult<ImageFileResult>.Failure(new ResultError(
                    "MedicalDevices.ImageQueryFailed", "Das Gerätebild konnte nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<ImageFileResult>.Success(image)
            : OperationResult<ImageFileResult>.Failure(operation.Errors.ToArray());
    }
}