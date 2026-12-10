using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public sealed record GetProgramUserDetailsQuery(Guid Id)
    : IQuery<OperationResult<ProgramUserDetailsResult>>;
