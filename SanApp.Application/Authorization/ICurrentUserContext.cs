namespace SanApp.Application.Authorization;

public interface ICurrentUserContext
{
    Task<Guid?> GetIdentityUserIdAsync(CancellationToken cancellationToken = default);
}
