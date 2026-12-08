using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public sealed record UnlockProgramUserCommand(Guid ProgramUserId) : ICommand<OperationResult>;
