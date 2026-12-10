using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class AssignRoleToUserCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<ProgramUser> programUsers,
    IRepository<Role> roles,
    IRepository<ProgramUserRole> assignments,
    IPermissionCacheInvalidator permissionCacheInvalidator,
    IUnitOfWork unitOfWork)
    : ICommandHandler<AssignRoleToUserCommand, OperationResult>
{
    public Task<OperationResult> Handle(AssignRoleToUserCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.RolesManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            var userId = new ProgramUserId(command.ProgramUserId);
            var roleId = new RoleId(command.RoleId);
            var user = await programUsers.FirstOrDefaultAsync(new ProgramUserByIdSpecification(userId), token)
                .ConfigureAwait(false);
            var role = await roles.FirstOrDefaultAsync(new RoleByIdSpecification(roleId), token).ConfigureAwait(false);
            if (user is null || role is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.AssignmentTargetNotFound", "Der Benutzer oder die Rolle wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            if (await assignments.FirstOrDefaultAsync(new ProgramUserRoleByPairSpecification(userId, roleId), token)
                    .ConfigureAwait(false) is not null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.AlreadyAssigned", "Diese Rolle ist dem Benutzer bereits zugewiesen.", ResultErrorType.Conflict));
            }

            var currentUser = await authorization.GetActiveProgramUserAsync(token).ConfigureAwait(false);
            if (!currentUser.IsSuccess || currentUser.Value is null)
            {
                return OperationResult.Failure(currentUser.Errors.ToArray());
            }

            await assignments.AddAsync(new ProgramUserRole(userId, roleId, DateTimeOffset.UtcNow, currentUser.Value.Id), token)
                .ConfigureAwait(false);
            return await permissionCacheInvalidator.InvalidateProgramUserAsync(userId, token).ConfigureAwait(false);
        }, cancellationToken);
}
