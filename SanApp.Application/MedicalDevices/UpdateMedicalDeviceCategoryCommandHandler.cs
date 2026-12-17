using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Common;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class UpdateMedicalDeviceCategoryCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceCategory> categories,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateMedicalDeviceCategoryCommand, OperationResult<MedicalDeviceCategoryResult>>
{
    public async Task<OperationResult<MedicalDeviceCategoryResult>> Handle(
        UpdateMedicalDeviceCategoryCommand command,
        CancellationToken cancellationToken)
    {
        MedicalDeviceCategoryResult? updatedCategory = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesConfigure, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (command.Id == Guid.Empty)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InvalidCategory", "Die Kategorie-ID ist ungültig.", ResultErrorType.Validation));
            }

            var categoryId = new MedicalDeviceCategoryId(command.Id);
            var category = await categories.FirstOrDefaultAsync(new MedicalDeviceCategoryByIdSpecification(categoryId), token)
                .ConfigureAwait(false);
            if (category is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.CategoryNotFound", "Die Kategorie wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 100)
            {
                return CreateMedicalDeviceCategoryCommandHandler.InvalidCategory();
            }

            if (!ImageUpload.IsValid(command.ImageData, command.ImageContentType))
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.InvalidCategoryImage",
                    "Das Defaultbild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.",
                    ResultErrorType.Validation));
            }

            var normalizedName = command.Name.Trim().ToUpperInvariant();
            if (await categories.FirstOrDefaultAsync(
                    new MedicalDeviceCategoryByNormalizedNameSpecification(normalizedName, categoryId), token)
                .ConfigureAwait(false) is not null)
            {
                return CreateMedicalDeviceCategoryCommandHandler.DuplicateCategory();
            }

            if (!category.TryUpdate(command.Name, command.IsActive)
                || !category.TrySetImage(command.ImageData, command.ImageContentType))
            {
                return CreateMedicalDeviceCategoryCommandHandler.InvalidCategory();
            }

            updatedCategory = MedicalDeviceCategoryResult.From(category);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceCategoryResult>.Failure(operation.Errors.ToArray());
        }

        return updatedCategory is null
            ? OperationResult<MedicalDeviceCategoryResult>.Failure(new ResultError(
                "MedicalDevices.CategoryUpdateFailed", "Die Kategorie konnte nicht geändert werden.", ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceCategoryResult>.Success(updatedCategory);
    }
}