using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class LockProgramUserCommandHandler(
    ICurrentUserAuthorization currentUserAuthorization,
    IRepository<ProgramUser> programUsers,
    IProgramUserIdentityService identityService,
    AdministratorInvariant administratorInvariant)
    : ICommandHandler<LockProgramUserCommand, OperationResult>
{
    public async Task<OperationResult> Handle(
        LockProgramUserCommand command,
        CancellationToken cancellationToken)
    {
        var authorizationResult = await currentUserAuthorization
            .EnsurePermissionAsync(PermissionCatalog.UsersManage, cancellationToken)
            .ConfigureAwait(false);
        if (!authorizationResult.IsSuccess)
        {
            return authorizationResult;
        }

        return await administratorInvariant.ExecuteIfAdministratorAccessRemainsAsync(
            new ProgramUserId(command.ProgramUserId),
            async transactionToken =>
            {
                var programUser = await programUsers.FirstOrDefaultAsync(
                    new ProgramUserByIdSpecification(new ProgramUserId(command.ProgramUserId)),
                    transactionToken).ConfigureAwait(false);
                if (programUser is null)
                {
                    return OperationResult.Failure(new ResultError(
                        "Users.NotFound",
                        "Der Benutzer wurde nicht gefunden.",
                        ResultErrorType.NotFound));
                }

                if (!programUser.Lock(DateTimeOffset.UtcNow))
                {
                    return OperationResult.Failure(new ResultError(
                        "Users.LockUnavailable",
                        "Das Benutzerkonto kann nicht gesperrt werden.",
                        ResultErrorType.Conflict));
                }

                return await identityService.SetAccountLockedAsync(
                    programUser.IdentityUserId,
                    true,
                    transactionToken).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
    }
}
