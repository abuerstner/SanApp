using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Roles;

public sealed record RevokePermissionFromRoleCommand(Guid RoleId, string PermissionKey) : ICommand<OperationResult>;
