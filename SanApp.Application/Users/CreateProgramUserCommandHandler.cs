using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class CreateProgramUserCommandHandler(
    ICurrentUserAuthorization currentUserAuthorization,
    IRepository<ProgramUser> programUsers,
    IProgramUserIdentityService identityService,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProgramUserCommand, OperationResult<ProgramUserDetailsResult>>
{
    public async Task<OperationResult<ProgramUserDetailsResult>> Handle(
        CreateProgramUserCommand command,
        CancellationToken cancellationToken)
    {
        ProgramUserDetailsResult? createdUser = null;
        var transactionResult = await unitOfWork.ExecuteInTransactionAsync(async transactionToken =>
        {
            var authorizationResult = await currentUserAuthorization
                .EnsurePermissionAsync(PermissionCatalog.UsersManage, transactionToken)
                .ConfigureAwait(false);
            if (!authorizationResult.IsSuccess)
            {
                return OperationResult.Failure(authorizationResult.Errors.ToArray());
            }

            if (!EmailAddress.TryCreate(command.Email, out var email) || email is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.InvalidEmail",
                    "Geben Sie eine gültige E-Mail-Adresse ein.",
                    ResultErrorType.Validation));
            }

            var existingUser = await programUsers.FirstOrDefaultAsync(
                new ProgramUserByEmailSpecification(email),
                transactionToken).ConfigureAwait(false);
            if (existingUser is not null)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.EmailAlreadyExists",
                    "Für diese E-Mail-Adresse ist bereits ein Benutzer vorhanden.",
                    ResultErrorType.Conflict));
            }

            var programUserId = ProgramUserId.New();
            var identityResult = await identityService.CreatePendingUserAsync(
                programUserId,
                email,
                transactionToken).ConfigureAwait(false);
            if (!identityResult.IsSuccess)
            {
                return OperationResult.Failure(identityResult.Errors.ToArray());
            }

            if (!ProgramUser.TryCreate(
                    programUserId,
                    email,
                    command.FirstName,
                    command.LastName,
                    identityResult.Value,
                    DateTimeOffset.UtcNow,
                    out var programUser)
                || programUser is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.InvalidProfile",
                    "Die Benutzerdaten sind ungültig.",
                    ResultErrorType.Validation));
            }

            await programUsers.AddAsync(programUser, transactionToken).ConfigureAwait(false);
            createdUser = ProgramUserDetailsResult.From(programUser);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!transactionResult.IsSuccess)
        {
            return OperationResult<ProgramUserDetailsResult>.Failure(transactionResult.Errors.ToArray());
        }

        return createdUser is null
            ? OperationResult<ProgramUserDetailsResult>.Failure(new ResultError(
                "Users.CreationFailed",
                "Der Benutzer konnte nicht erstellt werden.",
                ResultErrorType.Unavailable))
            : OperationResult<ProgramUserDetailsResult>.Success(createdUser);
    }
}
