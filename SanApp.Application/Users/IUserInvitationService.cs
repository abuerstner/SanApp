using SanApp.Application.Common.Results;

namespace SanApp.Application.Users;

public interface IUserInvitationService
{
    TimeSpan InvitationLifetime { get; }

    Task<OperationResult> SendInvitationAsync(
        Guid identityUserId,
        string email,
        string firstName,
        int generation,
        DateTimeOffset expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task<OperationResult> AcceptInvitationAsync(
        Guid identityUserId,
        int generation,
        string token,
        string password,
        CancellationToken cancellationToken = default);
}
