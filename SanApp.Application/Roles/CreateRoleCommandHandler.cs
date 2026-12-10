using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Roles;

namespace SanApp.Application.Roles;

public sealed class CreateRoleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateRoleCommand, OperationResult<RoleDetailsResult>>
{
    public async Task<OperationResult<RoleDetailsResult>> Handle(
        CreateRoleCommand command,
        CancellationToken cancellationToken)
    {
        RoleDetailsResult? createdRole = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.RolesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            var normalizedName = command.Name.Trim().ToUpperInvariant();
            if (await roles.FirstOrDefaultAsync(new RoleByNormalizedNameSpecification(normalizedName), token)
                    .ConfigureAwait(false) is not null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.NameAlreadyExists", "Eine Rolle mit diesem Namen ist bereits vorhanden.", ResultErrorType.Conflict));
            }

            if (!Role.TryCreate(RoleId.New(), command.Name, false, DateTimeOffset.UtcNow, out var role)
                || role is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.InvalidName", "Geben Sie einen gültigen Rollennamen ein.", ResultErrorType.Validation));
            }

            await roles.AddAsync(role, token).ConfigureAwait(false);
            createdRole = RoleDetailsResult.From(role);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<RoleDetailsResult>.Failure(operation.Errors.ToArray());
        }

        return createdRole is null
            ? OperationResult<RoleDetailsResult>.Failure(new ResultError(
                "Roles.CreationFailed", "Die Rolle konnte nicht erstellt werden.", ResultErrorType.Unavailable))
            : OperationResult<RoleDetailsResult>.Success(createdRole);
    }
}
