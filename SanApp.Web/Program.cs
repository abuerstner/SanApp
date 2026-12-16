using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using MudBlazor.Services;
using SanApp.Application;
using SanApp.Application.Authorization;
using SanApp.Application.Identity;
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
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapDefaultEndpoints();

app.Run();
