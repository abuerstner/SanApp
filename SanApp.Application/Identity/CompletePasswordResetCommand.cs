using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed record CompletePasswordResetCommand(
    Guid IdentityUserId,
    string Token,
    string NewPassword,
    string ConfirmPassword) : ICommand<OperationResult>;
