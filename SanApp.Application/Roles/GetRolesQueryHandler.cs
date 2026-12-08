using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class GetRolesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles,
    IRepository<ProgramUserRole> assignments)
    : IQueryHandler<GetRolesQuery, OperationResult<RoleListResult>>
{
    public async Task<OperationResult<RoleListResult>> Handle(GetRolesQuery query, CancellationToken cancellationToken)
    {
        var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.RolesView, cancellationToken)
            .ConfigureAwait(false);
        if (!permission.IsSuccess)
        {
            return OperationResult<RoleListResult>.Failure(permission.Errors.ToArray());
        }

        var roleItems = await roles.ListAsync(new RoleListSpecification(), cancellationToken).ConfigureAwait(false);
        var assignmentItems = await assignments.ListAsync(new AllProgramUserRolesSpecification(), cancellationToken)
            .ConfigureAwait(false);
        var assignmentCounts = assignmentItems.GroupBy(item => item.RoleId).ToDictionary(group => group.Key, group => group.Count());
        var result = roleItems
            .OrderBy(role => role.Name, StringComparer.OrdinalIgnoreCase)
            .Select(role => RoleDetailsResult.From(role, assignmentCounts.GetValueOrDefault(role.Id)))
            .ToArray();
        return OperationResult<RoleListResult>.Success(new RoleListResult(result));
    }
}
