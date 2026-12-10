using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Roles;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles;

namespace SanApp.Application.Permissions;

public sealed class GrantPermissionToRoleCommandHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles,
    IPermissionCacheInvalidator permissionCacheInvalidator,
    IUnitOfWork unitOfWork)
    : ICommandHandler<GrantPermissionToRoleCommand, OperationResult>
{
    public Task<OperationResult> Handle(GrantPermissionToRoleCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.PermissionsManage, token)
                .ConfigureAwait(false);
            if (!permission.IsSuccess)
            {
                return permission;
            }

            if (!PermissionKey.TryCreate(command.PermissionKey, out var permissionKey) || permissionKey is null
                || !PermissionCatalog.All.Any(item => item.Key == permissionKey.Value))
            {
                return OperationResult.Failure(new ResultError(
                    "Permissions.NotFound", "Die Berechtigung wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            var role = await roles.FirstOrDefaultAsync(new RoleByIdSpecification(new RoleId(command.RoleId)), token)
                .ConfigureAwait(false);
            if (role is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Roles.NotFound", "Die Rolle wurde nicht gefunden.", ResultErrorType.NotFound));
            }

            if (!role.GrantPermission(permissionKey, DateTimeOffset.UtcNow))
            {
                return OperationResult.Failure(new ResultError(
                    "Permissions.AlreadyGranted", "Die Berechtigung ist der Rolle bereits zugewiesen.", ResultErrorType.Conflict));
            }

            return await permissionCacheInvalidator.InvalidateRoleAsync(role.Id, token).ConfigureAwait(false);
        }, cancellationToken);
}
