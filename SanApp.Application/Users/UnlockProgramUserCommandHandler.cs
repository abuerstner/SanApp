using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class UnlockProgramUserCommandHandler(
    ICurrentUserAuthorization currentUserAuthorization,
    IRepository<ProgramUser> programUsers,
    IProgramUserIdentityService identityService,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UnlockProgramUserCommand, OperationResult>
{
    public Task<OperationResult> Handle(
        UnlockProgramUserCommand command,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async transactionToken =>
        {
            var authorizationResult = await currentUserAuthorization
                .EnsurePermissionAsync(PermissionCatalog.UsersManage, transactionToken)
                .ConfigureAwait(false);
            if (!authorizationResult.IsSuccess)
            {
                return authorizationResult;
            }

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

            if (!programUser.Unlock(DateTimeOffset.UtcNow))
            {
                return OperationResult.Failure(new ResultError(
                    "Users.UnlockUnavailable",
                    "Das Benutzerkonto kann nicht entsperrt werden.",
                    ResultErrorType.Conflict));
            }

            return await identityService.SetAccountLockedAsync(
                programUser.IdentityUserId,
                false,
                transactionToken).ConfigureAwait(false);
        }, cancellationToken);
}
