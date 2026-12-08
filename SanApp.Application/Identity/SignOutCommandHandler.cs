using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed class SignOutCommandHandler(IIdentityAuthenticationService authenticationService)
    : ICommandHandler<SignOutCommand, OperationResult>
{
    public Task<OperationResult> Handle(SignOutCommand command, CancellationToken cancellationToken) =>
        authenticationService.SignOutAsync(cancellationToken);
}
