using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class CreateMedicalDeviceCategoryCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceCategory> categories,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateMedicalDeviceCategoryCommand, OperationResult<MedicalDeviceCategoryResult>>
{
    public async Task<OperationResult<MedicalDeviceCategoryResult>> Handle(
        CreateMedicalDeviceCategoryCommand command,
        CancellationToken cancellationToken)
    {
        MedicalDeviceCategoryResult? createdCategory = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesConfigure, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 100)
            {
                return InvalidCategory();
            }

            var normalizedName = command.Name.Trim().ToUpperInvariant();
            if (await categories.FirstOrDefaultAsync(
                    new MedicalDeviceCategoryByNormalizedNameSpecification(normalizedName), token)
                .ConfigureAwait(false) is not null)
            {
                return DuplicateCategory();
            }

            if (!MedicalDeviceCategory.TryCreate(MedicalDeviceCategoryId.New(), command.Name, out var category)
                || category is null)
            {
                return InvalidCategory();
            }

            await categories.AddAsync(category, token).ConfigureAwait(false);
            createdCategory = MedicalDeviceCategoryResult.From(category);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<MedicalDeviceCategoryResult>.Failure(operation.Errors.ToArray());
        }

        return createdCategory is null
            ? OperationResult<MedicalDeviceCategoryResult>.Failure(new ResultError(
                "MedicalDevices.CategoryCreationFailed", "Die Kategorie konnte nicht erstellt werden.", ResultErrorType.Unavailable))
            : OperationResult<MedicalDeviceCategoryResult>.Success(createdCategory);
    }

    internal static OperationResult InvalidCategory() => OperationResult.Failure(new ResultError(
        "MedicalDevices.InvalidCategory", "Geben Sie eine gültige Kategoriebezeichnung mit höchstens 100 Zeichen ein.",
        ResultErrorType.Validation));

    internal static OperationResult DuplicateCategory() => OperationResult.Failure(new ResultError(
        "MedicalDevices.CategoryAlreadyExists", "Eine Kategorie mit dieser Bezeichnung ist bereits vorhanden.",
        ResultErrorType.Conflict));
}