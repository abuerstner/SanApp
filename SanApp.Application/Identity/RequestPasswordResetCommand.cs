using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed record PasswordResetRequestResult(string Message)
{
    public const string NeutralMessage = "Wenn ein aktives Konto zu dieser Adresse gehört, erhalten Sie eine E-Mail mit weiteren Schritten.";
}

public sealed record RequestPasswordResetCommand(string Email, string ClientIpAddress)
    : ICommand<OperationResult<PasswordResetRequestResult>>;
