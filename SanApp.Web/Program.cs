using System;
using System.Globalization;
using System.IO;
using System.Threading;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.FileProviders;
using MudBlazor.Services;
using Cortex.Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SanApp.Application;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Results;
using SanApp.Application.Identity;
using SanApp.Application.Permissions;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Vehicles;
using SanApp.Infrastructure;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using SanApp.Web.Authorization;
using SanApp.Web.Components;
using SanApp.Web.Configuration;
using SanApp.Web.State;
using SanApp.Web.Validation;
using SanApp.Web.Services;

var germanCulture = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = germanCulture;
CultureInfo.DefaultThreadCurrentUICulture = germanCulture;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddValidatedApplicationOptions(builder.Configuration);
builder.Services.AddFormValidation();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UserAccessState>();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .AddRequirements(new ActiveProgramUserRequirement(), new BootstrapPasswordChangeRequirement())
        .Build();
    options.AddPolicy(BootstrapPasswordChangeRequirement.PolicyName, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(IdentityClaimTypes.BootstrapPasswordChangeRequired, "true");
        policy.AddRequirements(new ActiveProgramUserRequirement());
    });
});
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddScoped<IAuthorizationHandler, BootstrapPasswordChangeHandler>();
builder.Services.AddScoped<IAuthorizationHandler, ActiveProgramUserHandler>();
builder.Services.AddScoped<AuthenticationStateCurrentUserContext>();
builder.Services.AddScoped<ICurrentUserContext, OperationCurrentUserContext>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
builder.Services.AddCascadingAuthenticationState();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.SlidingExpiration = true;
});
builder.Services.AddMudServices();
builder.Services.AddTransient<MudBlazor.MudLocalizer, GermanMudLocalizer>();
builder.Services.AddLocalizationInterceptor<MudBlazor.ILocalizationInterceptor>(services =>
{
    var loggerFactory = services.GetRequiredService<ILoggerFactory>();
    var localizer = services.GetRequiredService<MudBlazor.MudLocalizer>();
    return new MudBlazor.DefaultLocalizationInterceptor(loggerFactory, localizer)
    {
        IgnoreDefaultEnglish = true
    };
});
builder.Services.AddScoped<MedicalDeviceChangeNotifier>();
builder.Services.AddScoped<VehicleChangeNotifier>();
builder.Services.AddHostedService<MedicalDeviceNotificationBackgroundService>();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    if (app.Environment.IsDevelopment())
    {
        var databaseMigrator = scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();
        await databaseMigrator.MigrateAsync().ConfigureAwait(false);
    }

    var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
    var seedResult = await seeder.SeedAsync().ConfigureAwait(false);
    if (!seedResult.IsSuccess)
    {
        var errorCodes = string.Join(", ", seedResult.Errors.Select(error => error.Code));
        throw new InvalidOperationException($"Initial administrator setup failed: {errorCodes}");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
var webPicturesPath = Path.Combine(app.Environment.WebRootPath, "pictures");
var sourcePicturesPath = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "Pictures"));
var picturesPath = Directory.Exists(sourcePicturesPath) ? sourcePicturesPath : webPicturesPath;
if (Directory.Exists(picturesPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(picturesPath),
        RequestPath = "/pictures"
    });
}
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/vehicle-images/{id:guid}", async (Guid id, IMediator mediator, CancellationToken cancellationToken) =>
    {
        var result = await mediator.SendQueryAsync<OperationResult<ImageFileResult>>(
            new GetVehicleImageQuery(id), cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess && result.Value is not null)
        {
            return (IResult)Results.File(result.Value.Content, result.Value.ContentType);
        }

        return Results.NotFound();
    })
    .RequireAuthorization(PermissionCatalog.VehiclesView);
app.MapGet("/medical-device-images/{id:guid}", async (Guid id, IMediator mediator, CancellationToken cancellationToken) =>
    {
        var result = await mediator.SendQueryAsync<OperationResult<ImageFileResult>>(
            new GetMedicalDeviceImageQuery(id), cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess && result.Value is not null)
        {
            return (IResult)Results.File(result.Value.Content, result.Value.ContentType);
        }

        return Results.NotFound();
    })
    .RequireAuthorization(PermissionCatalog.MedicalDevicesView);
app.MapGet("/medical-device-category-images/{id:guid}", async (Guid id, IMediator mediator, CancellationToken cancellationToken) =>
    {
        var result = await mediator.SendQueryAsync<OperationResult<ImageFileResult>>(
            new GetMedicalDeviceCategoryImageQuery(id), cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess && result.Value is not null)
        {
            return (IResult)Results.File(result.Value.Content, result.Value.ContentType);
        }

        return Results.NotFound();
    })
    .RequireAuthorization();
app.MapGet("/vehicle-type-images/{id:guid}", async (Guid id, IMediator mediator, CancellationToken cancellationToken) =>
    {
        var result = await mediator.SendQueryAsync<OperationResult<ImageFileResult>>(
            new GetVehicleTypeImageQuery(id), cancellationToken).ConfigureAwait(false);
        if (result.IsSuccess && result.Value is not null)
        {
            return (IResult)Results.File(result.Value.Content, result.Value.ContentType);
        }

        return Results.NotFound();
    })
    .RequireAuthorization();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapDefaultEndpoints();

app.Run();
