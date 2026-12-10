using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public sealed record ResendUserInvitationCommand(Guid ProgramUserId)
    : ICommand<OperationResult<UserInvitationResult>>;

public sealed record UserInvitationResult(Guid InvitationId, int Generation, DateTimeOffset ExpiresAtUtc);
