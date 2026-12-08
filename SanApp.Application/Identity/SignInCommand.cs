using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed record SignInCommand(string Email, string Password, bool RememberMe)
    : ICommand<OperationResult<SignInOutcome>>;
