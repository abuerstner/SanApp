using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public sealed record LockProgramUserCommand(Guid ProgramUserId) : ICommand<OperationResult>;
