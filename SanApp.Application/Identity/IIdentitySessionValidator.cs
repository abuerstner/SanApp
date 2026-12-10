namespace SanApp.Application.Identity;

public interface IIdentitySessionValidator
{
    Task<bool> IsValidAsync(
        Guid identityUserId,
        string? securityStamp,
        bool mustChangeBootstrapPassword,
        CancellationToken cancellationToken = default);
}
