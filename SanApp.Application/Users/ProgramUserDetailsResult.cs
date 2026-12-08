using SanApp.Domain.Users;

namespace SanApp.Application.Users;

public sealed record ProgramUserDetailsResult(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    ProgramUserStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc)
{
    public static ProgramUserDetailsResult From(ProgramUser user) => new(
        user.Id.Value,
        user.Email.Value,
        user.FirstName,
        user.LastName,
        user.Status,
        user.CreatedAtUtc,
        user.UpdatedAtUtc);
}
