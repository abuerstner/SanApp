using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class GetRoleManagementOptionsQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles,
    IRepository<ProgramUser> users,
    IRepository<ProgramUserRole> assignments)
    : IQueryHandler<GetRoleManagementOptionsQuery, OperationResult<RoleManagementOptionsResult>>
{
    public async Task<OperationResult<RoleManagementOptionsResult>> Handle(
        GetRoleManagementOptionsQuery query,
        CancellationToken cancellationToken)
    {
        var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.RolesManage, cancellationToken)
            .ConfigureAwait(false);
        if (!permission.IsSuccess)
        {
            return OperationResult<RoleManagementOptionsResult>.Failure(permission.Errors.ToArray());
        }

        var roleItems = await roles.ListAsync(new RoleListSpecification(), cancellationToken).ConfigureAwait(false);
        var userItems = await users.ListAsync(new AllProgramUsersSpecification(), cancellationToken).ConfigureAwait(false);
        var assignmentItems = await assignments.ListAsync(new AllProgramUserRolesSpecification(), cancellationToken)
            .ConfigureAwait(false);
        var result = new RoleManagementOptionsResult(
            roleItems.OrderBy(role => role.Name, StringComparer.OrdinalIgnoreCase)
                .Select(role => RoleDetailsResult.From(role)).ToArray(),
            userItems.Select(user => new ProgramUserRoleOptionResult(user.Id.Value, user.Email.Value, user.FullName)).ToArray(),
            assignmentItems.Select(assignment => new ProgramUserRoleAssignmentResult(
                assignment.ProgramUserId.Value, assignment.RoleId.Value)).ToArray());
        return OperationResult<RoleManagementOptionsResult>.Success(result);
    }
}
