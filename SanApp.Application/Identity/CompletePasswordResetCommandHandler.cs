using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed class CompletePasswordResetCommandHandler(IPasswordResetService passwordResetService)
    : ICommandHandler<CompletePasswordResetCommand, OperationResult>
{
    public Task<OperationResult> Handle(CompletePasswordResetCommand command, CancellationToken cancellationToken) =>
        passwordResetService.CompleteAsync(
            command.IdentityUserId, command.Token, command.NewPassword, cancellationToken);
}
