using Cortex.Mediator.Commands;
using Microsoft.Extensions.Logging;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed class RequestPasswordResetCommandHandler(
    IPasswordResetService passwordResetService,
    ILogger<RequestPasswordResetCommandHandler> logger)
    : ICommandHandler<RequestPasswordResetCommand, OperationResult<PasswordResetRequestResult>>
{
    public async Task<OperationResult<PasswordResetRequestResult>> Handle(
        RequestPasswordResetCommand command,
        CancellationToken cancellationToken)
    {
        var result = await passwordResetService.RequestAsync(
                command.Email, command.ClientIpAddress, cancellationToken)
            .ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            logger.LogWarning("Password reset request processing failed. Error codes: {ErrorCodes}",
                string.Join(", ", result.Errors.Select(error => error.Code)));
        }

        return OperationResult<PasswordResetRequestResult>.Success(
            new PasswordResetRequestResult(PasswordResetRequestResult.NeutralMessage));
    }
}
