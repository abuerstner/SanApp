using SanApp.Application.Authorization;
using SanApp.Application.Mediation;

namespace SanApp.Web.Authorization;

/// <summary>
/// Resolves the current user from the scope that started the running mediator operation (for example the Blazor
/// circuit), because the operation scope has its own, uninitialized authentication state provider.
/// </summary>
public sealed class OperationCurrentUserContext(OperationScope operationScope, IServiceProvider services)
    : ICurrentUserContext
{
    public Task<Guid?> GetIdentityUserIdAsync(CancellationToken cancellationToken = default)
    {
        ICurrentUserContext context;
        try
        {
            context = Resolve();
        }
        catch (ObjectDisposedException) when (operationScope.CallerServices is not null)
        {
            return Task.FromResult<Guid?>(null);
        }

        return context.GetIdentityUserIdAsync(cancellationToken);
    }

    private ICurrentUserContext Resolve() =>
        operationScope.CallerServices is { } caller
            ? caller.GetRequiredService<ICurrentUserContext>()
            : services.GetRequiredService<AuthenticationStateCurrentUserContext>();
}
