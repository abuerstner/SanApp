using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class RemoveRoleFromUserCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<ProgramUserRole> assignments,
    IRepository<Role> roles,
    AdministratorInvariant administratorInvariant,
    IPermissionCacheInvalidator permissionCacheInvalidator,
    IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveRoleFromUserCommand, OperationResult>
{
    public async Task<OperationResult> Handle(RemoveRoleFromUserCommand command, CancellationToken cancellationToken)
    {
        var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.RolesManage, cancellationToken)
            .ConfigureAwait(false);
        if (!permission.IsSuccess)
        {
            return permission;
        }

        var userId = new ProgramUserId(command.ProgramUserId);
        var roleId = new RoleId(command.RoleId);
        var role = await roles.FirstOrDefaultAsync(new RoleByIdSpecification(roleId), cancellationToken)
            .ConfigureAwait(false);
        if (role is null)
        {
            return OperationResult.Failure(new ResultError(
                "Roles.NotFound", "Die Rolle wurde nicht gefunden.", ResultErrorType.NotFound));
        }

        async Task<OperationResult> RemoveWithinTransactionAsync(CancellationToken token)
        {
            var assignment = await assignments.FirstOrDefaultAsync(
                new ProgramUserRoleByPairSpecification(userId, roleId), token).ConfigureAwait(false);
            if (assignment is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.AssignmentNotFound", "Die Rollenzuweisung wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            assignments.Remove(assignment);
            return await permissionCacheInvalidator.InvalidateProgramUserAsync(userId, token).ConfigureAwait(false);
        }

        return role.IsSystemProtected
            ? await administratorInvariant.ExecuteIfAdministratorAccessRemainsAsync(
                userId, RemoveWithinTransactionAsync, cancellationToken).ConfigureAwait(false)
            : await unitOfWork.ExecuteInTransactionAsync(
                RemoveWithinTransactionAsync, cancellationToken).ConfigureAwait(false);
    }
}
