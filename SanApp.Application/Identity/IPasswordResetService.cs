using SanApp.Application.Common.Results;

namespace SanApp.Application.Identity;

public interface IPasswordResetService
{
    Task<OperationResult> RequestAsync(
        string email,
        string clientIpAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> CompleteAsync(
        Guid identityUserId,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default);
}
