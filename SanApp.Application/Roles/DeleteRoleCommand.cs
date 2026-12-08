using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Roles;

public sealed record DeleteRoleCommand(Guid RoleId) : ICommand<OperationResult>;
