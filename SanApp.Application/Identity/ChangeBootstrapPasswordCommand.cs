using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed record ChangeBootstrapPasswordCommand(
    string CurrentPassword,
    string NewPassword,
    string ConfirmPassword) : ICommand<OperationResult>;
