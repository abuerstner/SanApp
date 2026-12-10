using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Roles;
using SanApp.Domain.Roles;
using SanApp.Domain.Users;

namespace SanApp.Application.Permissions;

public sealed class GetCurrentUserPermissionsQueryHandler(
    ICurrentUserContext currentUserContext,
    IRepository<ProgramUser> programUsers,
    IRepository<ProgramUserRole> userRoles,
    IRepository<Role> roles)
    : IQueryHandler<GetCurrentUserPermissionsQuery, OperationResult<IReadOnlySet<string>>>
{
    public async Task<OperationResult<IReadOnlySet<string>>> Handle(
        GetCurrentUserPermissionsQuery query,
        CancellationToken cancellationToken)
    {
        var identityUserId = await currentUserContext.GetIdentityUserIdAsync(cancellationToken).ConfigureAwait(false);
        if (identityUserId is null)
        {
            return OperationResult<IReadOnlySet<string>>.Failure(
                new ResultError("Authorization.Unauthenticated", "Eine Anmeldung ist erforderlich.", ResultErrorType.Unauthorized));
        }

        var programUser = await programUsers.FirstOrDefaultAsync(
            new ProgramUserByIdentityIdSpecification(identityUserId.Value),
            cancellationToken).ConfigureAwait(false);
        if (programUser is null || programUser.Status != ProgramUserStatus.Active)
        {
            return OperationResult<IReadOnlySet<string>>.Failure(
                new ResultError("Authorization.InactiveAccount", "Das Benutzerkonto ist nicht aktiv.", ResultErrorType.Forbidden));
        }

        var assignments = await userRoles.ListAsync(
            new ProgramUserRolesByUserSpecification(programUser.Id),
            cancellationToken).ConfigureAwait(false);
        List<Role> assignedRoles = [];

        foreach (var assignment in assignments)
        {
            var role = await roles.FirstOrDefaultAsync(
                new RoleByIdSpecification(assignment.RoleId),
                cancellationToken).ConfigureAwait(false);
            if (role is null)
            {
                continue;
            }

            if (role.IsSystemProtected)
            {
                return OperationResult<IReadOnlySet<string>>.Success(
                    PermissionCatalog.All.Select(permission => permission.Key).ToHashSet(StringComparer.Ordinal));
            }

            assignedRoles.Add(role);
        }

        return OperationResult<IReadOnlySet<string>>.Success(
            EffectivePermissionCalculator.Calculate(assignedRoles));
    }
}
