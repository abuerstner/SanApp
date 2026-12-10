using Cortex.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SanApp.Application.Mediation;

public static class OperationScopeServiceCollectionExtensions
{
    /// <summary>
    /// Replaces the registered <see cref="IMediator"/> with a <see cref="ScopedMediator"/>. Call after the mediator
    /// itself has been registered.
    /// </summary>
    public static IServiceCollection AddOperationScopedMediator(this IServiceCollection services)
    {
        services.RemoveAll<IMediator>();
        services.AddScoped<OperationScope>();
        services.AddScoped<IMediator, ScopedMediator>();
        return services;
    }
}
