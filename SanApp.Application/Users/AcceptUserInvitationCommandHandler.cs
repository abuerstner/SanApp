using Cortex.Mediator.Commands;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class AcceptUserInvitationCommandHandler(
    IRepository<ProgramUser> programUsers,
    IUserInvitationService invitationService,
    IUnitOfWork unitOfWork)
    : ICommandHandler<AcceptUserInvitationCommand, OperationResult>
{
    public Task<OperationResult> Handle(
        AcceptUserInvitationCommand command,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(async transactionToken =>
        {
            var programUser = await programUsers.FirstOrDefaultAsync(
                new ProgramUserByIdentityIdWithInvitationsSpecification(command.IdentityUserId),
                transactionToken).ConfigureAwait(false);
            if (programUser is null || programUser.Status != ProgramUserStatus.Invited)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.InvitationInvalid",
                    "Der Einladungslink ist ungültig oder abgelaufen.",
                    ResultErrorType.NotFound));
            }

            var invitation = programUser.Invitations.FirstOrDefault(item => item.Generation == command.Generation);
            if (invitation is null
                || invitation.Status != UserInvitationStatus.Sent
                || invitation.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.InvitationInvalid",
                    "Der Einladungslink ist ungültig oder abgelaufen.",
                    ResultErrorType.Conflict));
            }

            var identityResult = await invitationService.AcceptInvitationAsync(
                programUser.IdentityUserId,
                command.Generation,
                command.Token,
                command.Password,
                transactionToken).ConfigureAwait(false);
            if (!identityResult.IsSuccess)
            {
                return identityResult;
            }

            if (!programUser.AcceptInvitation(invitation.Id, DateTimeOffset.UtcNow))
            {
                return OperationResult.Failure(new ResultError(
                    "Users.InvitationInvalid",
                    "Der Einladungslink ist ungültig oder abgelaufen.",
                    ResultErrorType.Conflict));
            }

            return OperationResult.Success();
        }, cancellationToken);
}
