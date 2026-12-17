using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceCategoryImageQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceCategory> categories,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetMedicalDeviceCategoryImageQuery, OperationResult<ImageFileResult>>
{
    public async Task<OperationResult<ImageFileResult>> Handle(
        GetMedicalDeviceCategoryImageQuery query,
        CancellationToken cancellationToken)
    {
        ImageFileResult? image = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await EnsurePermissionAsync(token).ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (query.CategoryId == Guid.Empty)
            {
                return ImageNotFound();
            }

            var category = await categories.FirstOrDefaultAsync(
                    new MedicalDeviceCategoryByIdSpecification(new MedicalDeviceCategoryId(query.CategoryId)), token)
                .ConfigureAwait(false);
            if (category?.ImageData is not { Length: > 0 } content
                || category.ImageContentType is not { Length: > 0 } contentType)
            {
                return ImageNotFound();
            }

            image = new ImageFileResult(content.ToArray(), contentType);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        return operation.IsSuccess
            ? image is null
                ? OperationResult<ImageFileResult>.Failure(new ResultError(
                    "MedicalDevices.CategoryImageQueryFailed", "Das Kategorienbild konnte nicht geladen werden.", ResultErrorType.Unavailable))
                : OperationResult<ImageFileResult>.Success(image)
            : OperationResult<ImageFileResult>.Failure(operation.Errors.ToArray());
    }

    private async Task<OperationResult> EnsurePermissionAsync(CancellationToken cancellationToken)
    {
        var view = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesView, cancellationToken)
            .ConfigureAwait(false);
        if (view.IsSuccess)
        {
            return view;
        }

        var manage = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesManage, cancellationToken)
            .ConfigureAwait(false);
        if (manage.IsSuccess)
        {
            return manage;
        }

        return await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesConfigure, cancellationToken)
            .ConfigureAwait(false);
    }

    private static OperationResult ImageNotFound() => OperationResult.Failure(new ResultError(
        "MedicalDevices.CategoryImageNotFound", "Das Kategorienbild wurde nicht gefunden.", ResultErrorType.NotFound));
}