using System.Security.Claims;
using Cortex.Mediator;
using Cortex.Mediator.DependencyInjection;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SanApp.Application;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Mediation;
using SanApp.Domain.Users;
using SanApp.Infrastructure;
using SanApp.Infrastructure.Persistence;
using SanApp.Web.Authorization;
using Xunit;

namespace SanApp.Web.Tests.Authorization;

public sealed class OperationScopeWiringTests
{
    [Fact]
    public async Task Mediator_operation_sees_the_current_user_of_the_calling_scope()
    {
        var identityUserId = Guid.NewGuid();
        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddCortexMediator([typeof(OperationScopeWiringTests)], _ => { });
        services.AddOperationScopedMediator();
        services.AddScoped<AuthenticationStateProvider>(_ => new FixedAuthenticationStateProvider(identityUserId));
        services.AddScoped<AuthenticationStateCurrentUserContext>();
        services.AddScoped<ICurrentUserContext, OperationCurrentUserContext>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var callerScope = provider.CreateAsyncScope();
        var mediator = callerScope.ServiceProvider.GetRequiredService<IMediator>();

        var result = await mediator.QueryAsync(new CurrentUserProbeQuery(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Equal(identityUserId, result);
        Assert.Equal(
            identityUserId,
            await callerScope.ServiceProvider.GetRequiredService<ICurrentUserContext>()
                .GetIdentityUserIdAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(true));
    }

    [Fact]
    public async Task Mediator_uses_the_current_scope_after_an_earlier_caller_is_disposed()
    {
        var identityUserId = Guid.NewGuid();
        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddCortexMediator([typeof(OperationScopeWiringTests)], _ => { });
        services.AddOperationScopedMediator();
        services.AddScoped<AuthenticationStateProvider>(_ => new FixedAuthenticationStateProvider(identityUserId));
        services.AddScoped<AuthenticationStateCurrentUserContext>();
        services.AddScoped<ICurrentUserContext, OperationCurrentUserContext>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        await using (var first = provider.CreateAsyncScope())
        {
            var firstMediator = first.ServiceProvider.GetRequiredService<IMediator>();
            Assert.Equal(identityUserId, await firstMediator.QueryAsync(new CurrentUserProbeQuery(), Xunit.TestContext.Current.CancellationToken));
        }

        await using var second = provider.CreateAsyncScope();
        var secondMediator = second.ServiceProvider.GetRequiredService<IMediator>();
        Assert.Equal(identityUserId, await secondMediator.QueryAsync(new CurrentUserProbeQuery(), Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Mediator_operation_fails_closed_when_caller_scope_is_disposed_mid_query()
    {
        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddCortexMediator([typeof(OperationScopeWiringTests)], _ => { });
        services.AddOperationScopedMediator();
        services.AddScoped<AuthenticationStateProvider>(_ => new FixedAuthenticationStateProvider(Guid.NewGuid()));
        services.AddScoped<AuthenticationStateCurrentUserContext>();
        services.AddScoped<ICurrentUserContext, OperationCurrentUserContext>();
        var gate = new QueryGate();
        services.AddSingleton(gate);
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var caller = provider.CreateAsyncScope();
        var mediator = caller.ServiceProvider.GetRequiredService<IMediator>();

        var pendingQuery = mediator.QueryAsync(new DelayedCurrentUserProbeQuery(), TestContext.Current.CancellationToken);
        await gate.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await caller.DisposeAsync();
        gate.Continue.TrySetResult();

        Assert.Null(await pendingQuery);
    }

    [Fact]
    public async Task Persistence_services_resolve_per_operation_with_a_context_of_their_own()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:sanapp"] = "Host=localhost;Database=wiring_test;Username=test;Password=test",
                ["Identity:PasswordRecovery:RateLimitKey"] = "wiring-only-test-key",
                ["Identity:PublicBaseUrl"] = "https://localhost/"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddDataProtection();
        services.AddApplication();
        services.AddInfrastructure(configuration);
        await using var provider = services.BuildServiceProvider(validateScopes: true);

        await using var firstScope = provider.CreateAsyncScope();
        await using var secondScope = provider.CreateAsyncScope();

        Assert.NotNull(firstScope.ServiceProvider.GetRequiredService<IRepository<ProgramUser>>());
        Assert.NotNull(firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.NotSame(
            firstScope.ServiceProvider.GetRequiredService<IRepository<ProgramUser>>(),
            firstScope.ServiceProvider.GetRequiredService<IRepository<ProgramUser>>());
        Assert.Same(
            firstScope.ServiceProvider.GetRequiredService<AppDbContext>(),
            firstScope.ServiceProvider.GetRequiredService<AppDbContext>());
        Assert.NotSame(
            firstScope.ServiceProvider.GetRequiredService<AppDbContext>(),
            secondScope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public sealed record CurrentUserProbeQuery : IQuery<Guid?>;

    public sealed record DelayedCurrentUserProbeQuery : IQuery<Guid?>;

    public sealed class QueryGate
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public sealed class DelayedCurrentUserProbeQueryHandler(ICurrentUserContext currentUserContext, QueryGate gate)
        : IQueryHandler<DelayedCurrentUserProbeQuery, Guid?>
    {
        public async Task<Guid?> Handle(DelayedCurrentUserProbeQuery query, CancellationToken cancellationToken)
        {
            gate.Started.TrySetResult();
            await gate.Continue.Task.WaitAsync(cancellationToken);
            return await currentUserContext.GetIdentityUserIdAsync(cancellationToken);
        }
    }

    public sealed class CurrentUserProbeQueryHandler(ICurrentUserContext currentUserContext)
        : IQueryHandler<CurrentUserProbeQuery, Guid?>
    {
        public Task<Guid?> Handle(CurrentUserProbeQuery query, CancellationToken cancellationToken) =>
            currentUserContext.GetIdentityUserIdAsync(cancellationToken);
    }

    private sealed class FixedAuthenticationStateProvider(Guid identityUserId) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, identityUserId.ToString())],
                "Test"))));
    }
}
