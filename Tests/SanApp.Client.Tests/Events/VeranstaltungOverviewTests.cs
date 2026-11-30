using System.Security.Claims;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor.Services;
using SanApp.Client.Pages.Events;
using SanApp.Client.Services;

namespace SanApp.Client.Tests.Events;

public sealed class VeranstaltungOverviewTests
{
    [Fact]
    public async Task SuccessfulEmptyOverviewIsDifferentFromLoadFailureAndCanRetry()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime(
            Response(503, "{\"title\":\"Unavailable\"}"),
            Response(200, "[]"));
        ConfigureServices(context, runtime);

        var cut = context.Render<Veranstaltungen>();
        cut.WaitForAssertion(() => Assert.Contains("Die Veranstaltungen konnten nicht geladen werden", cut.Markup));
        Assert.DoesNotContain("Es sind keine Veranstaltungen vorhanden.", cut.Markup);

        cut.FindAll("button").Single(button => button.TextContent.Contains("Erneut laden", StringComparison.Ordinal)).Click();

        cut.WaitForAssertion(() => Assert.Contains("Es sind keine Veranstaltungen vorhanden.", cut.Markup));
        Assert.Equal(2, runtime.Calls.Count(call => call.Path == "/api/veranstaltungen"));
    }

    [Fact]
    public async Task OverviewFormatsEventTimesInGermanBerlinTime()
    {
        await using var context = new BunitContext();
        var eventId = Guid.NewGuid();
        var runtime = new FakeJsRuntime(Response(200, $"[{EventJson(eventId, "Geplant", "v1")} ]"));
        ConfigureServices(context, runtime);

        var cut = context.Render<Veranstaltungen>();
        cut.WaitForAssertion(() => Assert.Contains("01.06.2026 10:00", cut.Markup));
        Assert.Contains("01.06.2026 12:00", cut.Markup);
    }

    [Fact]
    public async Task HelperCannotSeeStatusActionsOnEventDetails()
    {
        await using var context = new BunitContext();
        var eventId = Guid.NewGuid();
        var runtime = new FakeJsRuntime(Response(200, EventJson(eventId, "Geplant", "v1")));
        ConfigureServices(context, runtime, "Helfer");

        var cut = context.Render<VeranstaltungDetails>(parameters => parameters.Add(component => component.Id, eventId));
        cut.WaitForAssertion(() => Assert.Contains("Geplant", cut.Markup));

        Assert.DoesNotContain(cut.FindAll("button"), button =>
            button.TextContent.Trim() is "Aktiv" or "Abgesagt" or "Abgeschlossen" or "Bearbeiten" or "Löschen");
        Assert.DoesNotContain(runtime.Calls, call => call.Method is "PATCH" or "DELETE");
    }

    [Fact]
    public async Task ResponsibleCanDeletePlanningEventUsingItsCurrentVersion()
    {
        await using var context = new BunitContext();
        var eventId = Guid.NewGuid();
        var runtime = new FakeJsRuntime(
            Response(200, EventJson(eventId, "In Planung", "event-version")),
            Response(204, string.Empty));
        ConfigureServices(context, runtime, "Sandienstverantwortlicher");

        var cut = context.Render<VeranstaltungDetails>(parameters => parameters.Add(component => component.Id, eventId));
        cut.WaitForAssertion(() => Assert.Contains("In Planung", cut.Markup));
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Löschen").Click();

        cut.WaitForAssertion(() => Assert.EndsWith("/veranstaltungen", context.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri, StringComparison.Ordinal));
        var delete = Assert.Single(runtime.Calls, call => call.Method == "DELETE");
        Assert.Equal($"/api/veranstaltungen/{eventId:D}?version=event-version", delete.Path);
    }

    [Fact]
    public async Task DeleteConflictReloadsTheCurrentEventAndDoesNotRepeatTheWrite()
    {
        await using var context = new BunitContext();
        var eventId = Guid.NewGuid();
        var runtime = new FakeJsRuntime(
            Response(200, EventJson(eventId, "In Planung", "v1")),
            Response(409, "{\"title\":\"Die Veranstaltung wurde zwischenzeitlich geändert.\"}"),
            Response(200, EventJson(eventId, "Aktiv", "v2")));
        ConfigureServices(context, runtime, "Sandienstverantwortlicher");

        var cut = context.Render<VeranstaltungDetails>(parameters => parameters.Add(component => component.Id, eventId));
        cut.WaitForAssertion(() => Assert.Contains("In Planung", cut.Markup));
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Löschen").Click();

        cut.WaitForAssertion(() => Assert.Contains("Aktiv", cut.Markup));
        Assert.Single(runtime.Calls, call => call.Method == "DELETE");
        Assert.Equal(2, runtime.Calls.Count(call => call.Method == "GET"));
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() == "Löschen");
    }

    [Fact]
    public async Task StatusConflictReloadsTheCurrentEventAndDoesNotRepeatTheWrite()
    {
        await using var context = new BunitContext();
        var eventId = Guid.NewGuid();
        var runtime = new FakeJsRuntime(
            Response(200, EventJson(eventId, "In Planung", "v1")),
            Response(409, "{\"title\":\"Die Veranstaltung wurde zwischenzeitlich geändert. Laden Sie den aktuellen Stand neu.\"}"),
            Response(200, EventJson(eventId, "Geplant", "v2")));
        ConfigureServices(context, runtime, "Sandienstverantwortlicher");

        var cut = context.Render<VeranstaltungDetails>(parameters => parameters.Add(component => component.Id, eventId));
        cut.WaitForAssertion(() => Assert.Contains("In Planung", cut.Markup));
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Geplant").Click();

        cut.WaitForAssertion(() => Assert.Contains("Der aktuelle Stand wurde neu geladen.", cut.Markup));
        Assert.Contains("Geplant", cut.Markup);
        Assert.Equal(1, runtime.Calls.Count(call => call.Method == "PATCH"));
        Assert.Equal(2, runtime.Calls.Count(call => call.Method == "GET"));
        using var request = JsonDocument.Parse(Assert.Single(runtime.Calls.Where(call => call.Method == "PATCH")).Body!);
        Assert.Equal("v1", request.RootElement.GetProperty("version").GetString());
    }

    private static void ConfigureServices(BunitContext context, FakeJsRuntime runtime, params string[] roles)
    {
        var claims = roles.Select(role => new Claim(ClaimTypes.Role, role));
        context.Services.AddMudServices();
        context.Services.AddAuthorizationCore();
        context.Services.AddSingleton<IAuthorizationService, TestAuthorizationService>();
        context.Services.AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider(claims));
        context.Services.AddCascadingAuthenticationState();
        context.Services.AddSingleton<IJSRuntime>(runtime);
        context.Services.AddScoped<ApiClient>();
        context.Services.AddScoped<VeranstaltungenApi>();
    }

    private static string EventJson(Guid id, string status, string version) => JsonSerializer.Serialize(new
    {
        id,
        name = "Konzert",
        startzeitpunkt = "2026-06-01T10:00:00+02:00",
        endzeitpunkt = "2026-06-01T12:00:00+02:00",
        ort = "Berlin",
        auftraggeber = "Organisation",
        status,
        version
    });

    private static string Response(int statusCode, string body) =>
        JsonSerializer.Serialize(new { statusCode, contentType = "application/json", body });

    private sealed class TestAuthenticationStateProvider(IEnumerable<Claim> claims) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(
            new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))));
    }

    private sealed class TestAuthorizationService : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements)
        {
            var authorized = requirements.OfType<RolesAuthorizationRequirement>()
                .All(requirement => requirement.AllowedRoles.Any(user.IsInRole));
            return Task.FromResult(authorized ? AuthorizationResult.Success() : AuthorizationResult.Failed());
        }

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(AuthorizationResult.Failed());
    }

    private sealed class FakeJsRuntime(params string[] responses) : IJSRuntime
    {
        private readonly Queue<string> _responses = new(responses);
        public List<ApiCall> Calls { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.Equals(identifier, "sanAppApi.send", StringComparison.Ordinal))
            {
                return ValueTask.FromResult(default(TValue)!);
            }

            var arguments = args ?? [];
            Calls.Add(new ApiCall(
                arguments[0]?.ToString() ?? string.Empty,
                arguments[1]?.ToString() ?? string.Empty,
                arguments[2]?.ToString()));
            return ValueTask.FromResult(JsonSerializer.Deserialize<TValue>(
                _responses.Dequeue(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
        }
    }

    private sealed record ApiCall(string Method, string Path, string? Body);
}
