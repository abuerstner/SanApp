using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Roles;

public sealed record UpdateRoleCommand(Guid RoleId, string Name) : ICommand<OperationResult<RoleDetailsResult>>;
