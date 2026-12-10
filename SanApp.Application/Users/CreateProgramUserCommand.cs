using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public sealed record CreateProgramUserCommand(string Email, string FirstName, string LastName)
    : ICommand<OperationResult<ProgramUserDetailsResult>>;
