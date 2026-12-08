using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Roles;

public sealed class GetRoleDetailsQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<Role> roles,
    IRepository<ProgramUserRole> assignments)
    : IQueryHandler<GetRoleDetailsQuery, OperationResult<RoleDetailsResult>>
{
    public async Task<OperationResult<RoleDetailsResult>> Handle(GetRoleDetailsQuery query, CancellationToken cancellationToken)
    {
        var permission = await authorization.EnsurePermissionAsync(PermissionCatalog.RolesView, cancellationToken)
            .ConfigureAwait(false);
        if (!permission.IsSuccess)
        {
            return OperationResult<RoleDetailsResult>.Failure(permission.Errors.ToArray());
        }

        var roleId = new RoleId(query.RoleId);
        var role = await roles.FirstOrDefaultAsync(new RoleByIdSpecification(roleId), cancellationToken)
            .ConfigureAwait(false);
        if (role is null)
        {
            return OperationResult<RoleDetailsResult>.Failure(new ResultError(
                "Roles.NotFound", "Die Rolle wurde nicht gefunden.", ResultErrorType.NotFound));
        }

        var userAssignments = await assignments.ListAsync(new ProgramUserRolesByRoleSpecification(roleId), cancellationToken)
            .ConfigureAwait(false);
        return OperationResult<RoleDetailsResult>.Success(RoleDetailsResult.From(role, userAssignments.Count));
    }
}
