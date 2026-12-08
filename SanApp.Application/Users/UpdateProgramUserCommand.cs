using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public sealed record UpdateProgramUserCommand(Guid Id, string FirstName, string LastName)
    : ICommand<OperationResult<ProgramUserDetailsResult>>;
