using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public sealed record SignOutCommand : ICommand<OperationResult>;
