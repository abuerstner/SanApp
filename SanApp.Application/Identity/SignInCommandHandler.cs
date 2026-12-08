using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed class SignInCommandHandler(IIdentityAuthenticationService authenticationService)
    : ICommandHandler<SignInCommand, OperationResult<SignInOutcome>>
{
    public Task<OperationResult<SignInOutcome>> Handle(
        SignInCommand command,
        CancellationToken cancellationToken) =>
        authenticationService.SignInAsync(command.Email, command.Password, command.RememberMe, cancellationToken);
}
