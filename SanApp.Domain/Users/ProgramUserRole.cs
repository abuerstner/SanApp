using SanApp.Domain.Roles;

namespace SanApp.Domain.Users;

public sealed record ProgramUserRole(
    ProgramUserId ProgramUserId,
    RoleId RoleId,
    DateTimeOffset AssignedAtUtc,
    ProgramUserId? AssignedByUserId);
