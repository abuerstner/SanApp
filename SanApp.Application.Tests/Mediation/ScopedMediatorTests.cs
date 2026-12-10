using Cortex.Mediator;
using Cortex.Mediator.DependencyInjection;
using Cortex.Mediator.Queries;
using Microsoft.Extensions.DependencyInjection;
using SanApp.Application.Mediation;
using Xunit;

namespace SanApp.Application.Tests.Mediation;

public sealed class ScopedMediatorTests
{
    [Fact]
    public async Task Each_top_level_call_runs_in_its_own_scope()
    {
        await using var provider = BuildProvider();
        await using var callerScope = provider.CreateAsyncScope();
        var mediator = callerScope.ServiceProvider.GetRequiredService<IMediator>();

        var first = await mediator.QueryAsync(new ScopeProbeQuery(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);
        var second = await mediator.QueryAsync(new ScopeProbeQuery(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        var callerProbe = callerScope.ServiceProvider.GetRequiredService<ScopeProbe>();
        Assert.NotEqual(first.ScopeId, second.ScopeId);
        Assert.NotEqual(callerProbe.Id, first.ScopeId);
        Assert.NotEqual(callerProbe.Id, second.ScopeId);
    }

    [Fact]
    public async Task Concurrent_calls_do_not_share_scoped_services()
    {
        await using var provider = BuildProvider();
        await using var callerScope = provider.CreateAsyncScope();
        var mediator = callerScope.ServiceProvider.GetRequiredService<IMediator>();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
                mediator.QueryAsync(new ScopeProbeQuery(), TestContext.Current.CancellationToken)))
            .ConfigureAwait(true);

        Assert.Equal(results.Length, results.Select(result => result.ScopeId).Distinct().Count());
    }

    [Fact]
    public async Task Nested_calls_reuse_the_scope_of_the_running_operation()
    {
        await using var provider = BuildProvider();
        await using var callerScope = provider.CreateAsyncScope();
        var mediator = callerScope.ServiceProvider.GetRequiredService<IMediator>();

        var result = await mediator.QueryAsync(new NestedScopeProbeQuery(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Equal(result.OuterScopeId, result.InnerScopeId);
    }

    [Fact]
    public async Task Operation_scope_exposes_the_calling_scope()
    {
        await using var provider = BuildProvider();
        await using var callerScope = provider.CreateAsyncScope();
        var mediator = callerScope.ServiceProvider.GetRequiredService<IMediator>();

        var result = await mediator.QueryAsync(new CallerScopeProbeQuery(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Equal(callerScope.ServiceProvider.GetRequiredService<ScopeProbe>().Id, result);
    }

    [Fact]
    public async Task Operation_scope_is_disposed_when_the_call_completes()
    {
        await using var provider = BuildProvider();
        await using var callerScope = provider.CreateAsyncScope();
        var mediator = callerScope.ServiceProvider.GetRequiredService<IMediator>();

        var result = await mediator.QueryAsync(new ScopeProbeQuery(), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.True(result.Probe.IsDisposed);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopeProbe>();
        services.AddCortexMediator([typeof(ScopedMediatorTests)], _ => { });
        services.AddOperationScopedMediator();
        return services.BuildServiceProvider(validateScopes: true);
    }

    public sealed class ScopeProbe : IDisposable
    {
        public Guid Id { get; } = Guid.NewGuid();

        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    public sealed record ScopeProbeResult(Guid ScopeId, ScopeProbe Probe);

    public sealed record ScopeProbeQuery : IQuery<ScopeProbeResult>;

    public sealed record NestedScopeProbeResult(Guid OuterScopeId, Guid InnerScopeId);

    public sealed record NestedScopeProbeQuery : IQuery<NestedScopeProbeResult>;

    public sealed record CallerScopeProbeQuery : IQuery<Guid>;

    public sealed class ScopeProbeQueryHandler(ScopeProbe probe) : IQueryHandler<ScopeProbeQuery, ScopeProbeResult>
    {
        public async Task<ScopeProbeResult> Handle(ScopeProbeQuery query, CancellationToken cancellationToken)
        {
            await Task.Yield();
            return new ScopeProbeResult(probe.Id, probe);
        }
    }

    public sealed class NestedScopeProbeQueryHandler(ScopeProbe probe, IMediator mediator)
        : IQueryHandler<NestedScopeProbeQuery, NestedScopeProbeResult>
    {
        public async Task<NestedScopeProbeResult> Handle(
            NestedScopeProbeQuery query,
            CancellationToken cancellationToken)
        {
            var inner = await mediator.QueryAsync(new ScopeProbeQuery(), cancellationToken).ConfigureAwait(false);
            return new NestedScopeProbeResult(probe.Id, inner.ScopeId);
        }
    }

    public sealed class CallerScopeProbeQueryHandler(OperationScope operationScope)
        : IQueryHandler<CallerScopeProbeQuery, Guid>
    {
        public Task<Guid> Handle(CallerScopeProbeQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(operationScope.CallerServices!.GetRequiredService<ScopeProbe>().Id);
    }
}
