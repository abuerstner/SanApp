using Cortex.Mediator.DependencyInjection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SanApp.Application.Authorization;
using SanApp.Application.Behaviors;
using SanApp.Application.Mediation;
using SanApp.Application.Users;

namespace SanApp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assemblyMarker = typeof(DependencyInjection);
        services.AddValidatorsFromAssembly(assemblyMarker.Assembly);
        services.AddCortexMediator([assemblyMarker], options =>
        {
            options.AddOpenCommandPipelineBehavior(typeof(CommandValidationBehavior<,>));
            options.AddOpenQueryPipelineBehavior(typeof(QueryValidationBehavior<,>));
            options.AddOpenCommandPipelineBehavior(typeof(CommandLoggingBehavior<,>));
            options.AddOpenQueryPipelineBehavior(typeof(QueryLoggingBehavior<,>));
            options.AddOpenNotificationPipelineBehavior(typeof(NotificationLoggingBehavior<>));
        });
        services.AddOperationScopedMediator();
        services.AddScoped<ICurrentUserAuthorization, CurrentUserAuthorization>();
        services.AddSingleton<SanApp.Domain.Users.AdministratorAccessPolicy>();
        services.AddScoped<AdministratorInvariant>();

        return services;
    }
}
