using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed class ChangeBootstrapPasswordCommandHandler(IIdentityAuthenticationService authenticationService)
    : ICommandHandler<ChangeBootstrapPasswordCommand, OperationResult>
{
    public Task<OperationResult> Handle(
        ChangeBootstrapPasswordCommand command,
        CancellationToken cancellationToken) =>
        authenticationService.ChangeBootstrapPasswordAsync(
            command.CurrentPassword,
            command.NewPassword,
            cancellationToken);
}
