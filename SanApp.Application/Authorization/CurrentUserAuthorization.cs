using Cortex.Mediator;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.Users;

namespace SanApp.Application.Authorization;

public sealed class CurrentUserAuthorization(
    ICurrentUserContext currentUserContext,
    IRepository<ProgramUser> programUsers,
    IMediator mediator) : ICurrentUserAuthorization
{
    public async Task<OperationResult<ProgramUser>> GetActiveProgramUserAsync(
        CancellationToken cancellationToken = default)
    {
        var identityUserId = await currentUserContext.GetIdentityUserIdAsync(cancellationToken).ConfigureAwait(false);
        if (identityUserId is null)
        {
            return OperationResult<ProgramUser>.Failure(
                new ResultError("Authorization.Unauthenticated", "Eine Anmeldung ist erforderlich.", ResultErrorType.Unauthorized));
        }

        var user = await programUsers.FirstOrDefaultAsync(
            new ProgramUserByIdentityIdSpecification(identityUserId.Value),
            cancellationToken).ConfigureAwait(false);
        if (user is null || user.Status != ProgramUserStatus.Active)
        {
            return OperationResult<ProgramUser>.Failure(
                new ResultError("Authorization.InactiveAccount", "Das Benutzerkonto ist nicht aktiv.", ResultErrorType.Forbidden));
        }

        return OperationResult<ProgramUser>.Success(user);
    }

    public async Task<OperationResult> EnsurePermissionAsync(
        string permissionKey,
        CancellationToken cancellationToken = default)
    {
        var userResult = await GetActiveProgramUserAsync(cancellationToken).ConfigureAwait(false);
        if (!userResult.IsSuccess)
        {
            return OperationResult.Failure(userResult.Errors.ToArray());
        }

        var permissionsResult = await mediator.QueryAsync(
            new GetCurrentUserPermissionsQuery(),
            cancellationToken).ConfigureAwait(false);
        if (!permissionsResult.IsSuccess || permissionsResult.Value is null)
        {
            return OperationResult.Failure(permissionsResult.Errors.ToArray());
        }

        return permissionsResult.Value.Contains(permissionKey)
            ? OperationResult.Success()
            : OperationResult.Failure(new ResultError(
                "Authorization.PermissionDenied",
                "Für diese Aktion fehlt die erforderliche Berechtigung.",
                ResultErrorType.Forbidden));
    }
}
