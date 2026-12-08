using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Roles;
using SanApp.Domain.Roles;

namespace SanApp.Application.Permissions;

public sealed class GetRolesForPermissionManagementQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles)
    : IQueryHandler<GetRolesForPermissionManagementQuery, OperationResult<RoleListResult>>
{
    public async Task<OperationResult<RoleListResult>> Handle(
        GetRolesForPermissionManagementQuery query,
        CancellationToken cancellationToken)
    {
        var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.PermissionsManage, cancellationToken)
            .ConfigureAwait(false);
        if (!permission.IsSuccess)
        {
            return OperationResult<RoleListResult>.Failure(permission.Errors.ToArray());
        }

        var roleItems = await roles.ListAsync(new RoleListSpecification(), cancellationToken).ConfigureAwait(false);
        var result = roleItems.OrderBy(role => role.Name, StringComparer.OrdinalIgnoreCase)
            .Select(role => RoleDetailsResult.From(role)).ToArray();
        return OperationResult<RoleListResult>.Success(new RoleListResult(result));
    }
}
