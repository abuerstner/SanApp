using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public sealed record AcceptUserInvitationCommand(
    Guid IdentityUserId,
    int Generation,
    string Token,
    string Password,
    string ConfirmPassword) : ICommand<OperationResult>;
