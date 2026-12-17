using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class SetMedicalDeviceCategoryActiveCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceCategory> categories,
    IUnitOfWork unitOfWork)
    : ICommandHandler<SetMedicalDeviceCategoryActiveCommand, OperationResult<MedicalDeviceCategoryResult>>
{
    public async Task<OperationResult<MedicalDeviceCategoryResult>> Handle(
        SetMedicalDeviceCategoryActiveCommand command,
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

            var category = await categories.FirstOrDefaultAsync(
                    new MedicalDeviceCategoryByIdSpecification(new MedicalDeviceCategoryId(command.Id)), token)
                .ConfigureAwait(false);
            if (category is null)
            {
                return OperationResult.Failure(new ResultError(
                    "MedicalDevices.CategoryNotFound", "Die Kategorie wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            if (!category.TryUpdate(category.Name, command.IsActive))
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