using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using SanApp.Application.Authorization;

namespace SanApp.Web.Authorization;

public sealed class AuthenticationStateCurrentUserContext : ICurrentUserContext, IDisposable
{
    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private Task<AuthenticationState>? _authenticationStateTask;

    public AuthenticationStateCurrentUserContext(
        AuthenticationStateProvider authenticationStateProvider,
        IHttpContextAccessor httpContextAccessor)
    {
        _authenticationStateProvider = authenticationStateProvider;
        _httpContextAccessor = httpContextAccessor;
        _authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
    }

    public async Task<Guid?> GetIdentityUserIdAsync(CancellationToken cancellationToken = default)
    {
        var user = await GetUserAsync().ConfigureAwait(false);
        var identity = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(identity, out var identityUserId) ? identityUserId : null;
    }

    public void Dispose() =>
        _authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;

    private async Task<ClaimsPrincipal> GetUserAsync()
    {
        var authenticationStateTask = Volatile.Read(ref _authenticationStateTask);
        if (authenticationStateTask is null)
        {
            try
            {
                authenticationStateTask = _authenticationStateProvider.GetAuthenticationStateAsync();
                _ = Interlocked.CompareExchange(ref _authenticationStateTask, authenticationStateTask, null);
                authenticationStateTask = Volatile.Read(ref _authenticationStateTask)!;
            }
            catch (InvalidOperationException) when (_httpContextAccessor.HttpContext is { } httpContext)
            {
                // Plain HTTP pipeline (e.g. authorization middleware): no Razor component DI scope yet.
                return httpContext.User;
            }
        }

        return (await authenticationStateTask.ConfigureAwait(false)).User;
    }

    private void OnAuthenticationStateChanged(Task<AuthenticationState> authenticationStateTask) =>
        Volatile.Write(ref _authenticationStateTask, authenticationStateTask);
}
