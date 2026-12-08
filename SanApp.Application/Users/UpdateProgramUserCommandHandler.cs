using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class UpdateProgramUserCommandHandler(
    ICurrentUserAuthorization currentUserAuthorization,
    IRepository<ProgramUser> programUsers,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateProgramUserCommand, OperationResult<ProgramUserDetailsResult>>
{
    public async Task<OperationResult<ProgramUserDetailsResult>> Handle(
        UpdateProgramUserCommand command,
        CancellationToken cancellationToken)
    {
        ProgramUserDetailsResult? updatedUser = null;
        var transactionResult = await unitOfWork.ExecuteInTransactionAsync(async transactionToken =>
        {
            var authorizationResult = await currentUserAuthorization
                .EnsurePermissionAsync(PermissionCatalog.UsersManage, transactionToken)
                .ConfigureAwait(false);
            if (!authorizationResult.IsSuccess)
            {
                return OperationResult.Failure(authorizationResult.Errors.ToArray());
            }

            var programUser = await programUsers.FirstOrDefaultAsync(
                new ProgramUserByIdSpecification(new ProgramUserId(command.Id)),
                transactionToken).ConfigureAwait(false);
            if (programUser is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.NotFound",
                    "Der Benutzer wurde nicht gefunden.",
                    ResultErrorType.NotFound));
            }

            if (!programUser.UpdateProfile(command.FirstName, command.LastName, DateTimeOffset.UtcNow))
            {
                return OperationResult.Failure(new ResultError(
                    "Users.InvalidProfile",
                    "Vor- und Nachname müssen angegeben werden.",
                    ResultErrorType.Validation));
            }

            updatedUser = ProgramUserDetailsResult.From(programUser);
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!transactionResult.IsSuccess)
        {
            return OperationResult<ProgramUserDetailsResult>.Failure(transactionResult.Errors.ToArray());
        }

        return updatedUser is null
            ? OperationResult<ProgramUserDetailsResult>.Failure(new ResultError(
                "Users.UpdateFailed",
                "Der Benutzer konnte nicht aktualisiert werden.",
                ResultErrorType.Unavailable))
            : OperationResult<ProgramUserDetailsResult>.Success(updatedUser);
    }
}
