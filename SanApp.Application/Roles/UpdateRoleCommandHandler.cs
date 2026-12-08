using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Roles;

namespace SanApp.Application.Roles;

public sealed class UpdateRoleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateRoleCommand, OperationResult<RoleDetailsResult>>
{
    public async Task<OperationResult<RoleDetailsResult>> Handle(
        UpdateRoleCommand command,
        CancellationToken cancellationToken)
    {
        RoleDetailsResult? updatedRole = null;
        var operation = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.RolesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            var roleId = new RoleId(command.RoleId);
            var role = await roles.FirstOrDefaultAsync(new RoleByIdSpecification(roleId), token).ConfigureAwait(false);
            if (role is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.NotFound", "Die Rolle wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            var normalizedName = command.Name.Trim().ToUpperInvariant();
            if (await roles.FirstOrDefaultAsync(
                    new RoleByNormalizedNameSpecification(normalizedName, roleId), token).ConfigureAwait(false) is not null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.NameAlreadyExists", "Eine Rolle mit diesem Namen ist bereits vorhanden.", ResultErrorType.Conflict));
            }

            if (!role.Rename(command.Name, DateTimeOffset.UtcNow))
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.CannotRename", "Diese Rolle kann nicht umbenannt werden.", ResultErrorType.Conflict));
            }

            updatedRole = RoleDetailsResult.From(role);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!operation.IsSuccess)
        {
            return OperationResult<RoleDetailsResult>.Failure(operation.Errors.ToArray());
        }

        return updatedRole is null
            ? OperationResult<RoleDetailsResult>.Failure(new ResultError(
                "Roles.UpdateFailed", "Die Rolle konnte nicht aktualisiert werden.", ResultErrorType.Unavailable))
            : OperationResult<RoleDetailsResult>.Success(updatedRole);
    }
}
