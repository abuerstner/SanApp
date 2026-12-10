using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class DeleteRoleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles,
    IRepository<ProgramUserRole> assignments,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteRoleCommand, OperationResult>
{
    public Task<OperationResult> Handle(DeleteRoleCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async token =>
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

            var assignedUsers = await assignments.ListAsync(new ProgramUserRolesByRoleSpecification(roleId), token)
                .ConfigureAwait(false);
            if (!role.CanDelete(assignedUsers.Count))
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.CannotDelete", "Systemgeschützte oder zugewiesene Rollen können nicht gelöscht werden.", ResultErrorType.Conflict));
            }

            roles.Remove(role);
            return OperationResult.Success();
        }, cancellationToken);
}
