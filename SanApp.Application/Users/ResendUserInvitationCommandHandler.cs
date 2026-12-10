using Cortex.Mediator.Commands;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Users.Specifications;
using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed class ResendUserInvitationCommandHandler(
    ICurrentUserAuthorization currentUserAuthorization,
    IRepository<ProgramUser> programUsers,
    IRepository<UserInvitation> invitations,
    IUserInvitationService invitationService,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ResendUserInvitationCommand, OperationResult<UserInvitationResult>>
{
    public async Task<OperationResult<UserInvitationResult>> Handle(
        ResendUserInvitationCommand command,
        CancellationToken cancellationToken)
    {
        ProgramUser? userForDelivery = null;
        UserInvitation? invitationForDelivery = null;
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
                new ProgramUserByIdWithInvitationsSpecification(new ProgramUserId(command.ProgramUserId)),
                transactionToken).ConfigureAwait(false);
            if (programUser is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.NotFound",
                    "Der Benutzer wurde nicht gefunden.",
                    ResultErrorType.NotFound));
            }

            var invitation = programUser.CreateInvitation(DateTimeOffset.UtcNow, invitationService.InvitationLifetime);
            if (invitation is null)
            {
                return OperationResult.Failure(new ResultError(
                    "Users.InvitationUnavailable",
                    "Für dieses Benutzerkonto kann keine Einladung erstellt werden.",
                    ResultErrorType.Conflict));
            }

            await invitations.AddAsync(invitation, transactionToken).ConfigureAwait(false);
            userForDelivery = programUser;
            invitationForDelivery = invitation;
            return OperationResult.Success();
        }, cancellationToken).ConfigureAwait(false);

        if (!transactionResult.IsSuccess)
        {
            return OperationResult<UserInvitationResult>.Failure(transactionResult.Errors.ToArray());
        }

        if (userForDelivery is null || invitationForDelivery is null)
        {
            return OperationResult<UserInvitationResult>.Failure(new ResultError(
                "Users.InvitationUnavailable",
                "Die Einladung konnte nicht vorbereitet werden.",
                ResultErrorType.Unavailable));
        }

        var deliveryResult = await invitationService.SendInvitationAsync(
            userForDelivery.IdentityUserId,
            userForDelivery.Email.Value,
            userForDelivery.FirstName,
            invitationForDelivery.Generation,
            invitationForDelivery.ExpiresAtUtc,
            cancellationToken).ConfigureAwait(false);
        if (!deliveryResult.IsSuccess)
        {
            if (!userForDelivery.MarkInvitationDeliveryFailed(invitationForDelivery.Id, DateTimeOffset.UtcNow))
            {
                return OperationResult<UserInvitationResult>.Failure(new ResultError(
                    "Users.InvitationStatusUpdateFailed",
                    "Der Versand ist fehlgeschlagen und der Einladungsstatus konnte nicht aktualisiert werden.",
                    ResultErrorType.Unavailable));
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return OperationResult<UserInvitationResult>.Failure(deliveryResult.Errors.ToArray());
        }

        if (!userForDelivery.MarkInvitationSent(invitationForDelivery.Id, DateTimeOffset.UtcNow))
        {
            return OperationResult<UserInvitationResult>.Failure(new ResultError(
                "Users.InvitationStatusUpdateFailed",
                "Die Einladung wurde erstellt, konnte aber nicht als versendet markiert werden.",
                ResultErrorType.Conflict));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult<UserInvitationResult>.Success(new UserInvitationResult(
            invitationForDelivery.Id,
            invitationForDelivery.Generation,
            invitationForDelivery.ExpiresAtUtc));
    }
}
