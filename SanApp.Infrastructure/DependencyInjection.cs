using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SanApp.Application.Common.Email;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Authorization;
using SanApp.Application.Identity;
using SanApp.Application.Users;
using SanApp.Application.Vehicles;
using SanApp.Domain.Common;
using SanApp.Infrastructure.Email;
using SanApp.Infrastructure.Events;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.MedicalDevices;
using SanApp.Infrastructure.Persistence;
using SanApp.Infrastructure.Persistence.Repositories;
using SanApp.Infrastructure.Persistence.Specifications;
using SanApp.Infrastructure.Vehicles;

namespace SanApp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContextFactory<AppDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("sanapp"),
            postgres => postgres.MigrationsAssembly(typeof(DependencyInjection).Assembly.GetName().Name)));
        services.AddScoped(provider => provider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

        services.AddIdentityCore<SanAppIdentityUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddTokenProvider<InvitationTokenProvider>(InvitationTokenProvider.ProviderName)
            .AddClaimsPrincipalFactory<BootstrapClaimsPrincipalFactory>();
        services.AddIdentityConfiguration(configuration);

        services.AddSingleton<SpecificationEvaluator>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IDatabaseMigrator, DatabaseMigrator>();
        services.AddTransient(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddTransient<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IAdministratorInvariantRepository, AdministratorInvariantRepository>();
        services.AddScoped<IDomainEventDispatcher, CortexDomainEventDispatcher>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IdentitySeeder>();
        services.AddScoped<IProgramUserIdentityService, ProgramUserIdentityService>();
        services.AddScoped<IPermissionCacheInvalidator, PermissionCacheInvalidator>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<SanApp.Application.MedicalDevices.IMedicalDeviceClock, BerlinMedicalDeviceClock>();
        services.AddScoped<SanApp.Application.MedicalDevices.IMedicalDeviceStatusSynchronizer, MedicalDeviceStatusSynchronizer>();
        services.AddScoped<SanApp.Application.MedicalDevices.IMedicalDeviceInventoryNumberGenerator, PostgresMedicalDeviceInventoryNumberGenerator>();
        services.AddScoped<SanApp.Application.MedicalDevices.IMedicalDeviceSynchronizationLock, PostgresMedicalDeviceSynchronizationLock>();
        services.AddScoped<IVehicleClock, BerlinVehicleClock>();
        services.AddScoped<IVehicleStatusSynchronizer, VehicleStatusSynchronizer>();
        services.AddScoped<MedicalDeviceNotificationDeliveryProcessor>();
        services.AddScoped<PasswordResetRateLimiter>();
        services.AddScoped<IUserInvitationService, UserInvitationService>();
        services.AddScoped<SanApp.Application.Identity.IIdentityAuthenticationService, IdentityAuthenticationService>();
        services.AddScoped<SanApp.Application.Identity.IIdentitySessionValidator, IdentitySessionValidator>();

        return services;
    }
}
