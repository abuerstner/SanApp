using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Roles;

public sealed record CreateRoleCommand(string Name) : ICommand<OperationResult<RoleDetailsResult>>;
