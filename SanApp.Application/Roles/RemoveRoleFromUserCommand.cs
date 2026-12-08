using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Roles;

public sealed record RemoveRoleFromUserCommand(Guid ProgramUserId, Guid RoleId) : ICommand<OperationResult>;
