using System.Security.Claims;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor.Services;
using SanApp.Client.Pages.Events;
using SanApp.Client.Services;

namespace SanApp.Client.Tests.Events;

public sealed class VeranstaltungFormTests
{
    [Fact]
    public async Task BerlinGapIsRejectedAndBothAmbiguousTimesRequireAnExplicitChoice()
    {
        var eventId = Guid.NewGuid();
        var runtime = new FakeJsRuntime(Response(201, JsonSerializer.Serialize(new
        {
            vorgang = new { zustand = "erfolgreich" },
            veranstaltung = Event(eventId, "Konzert", "In Planung", "v1")
        })));
        await using var context = new BunitContext();
        ConfigureServices(context, runtime);

        var cut = context.Render<VeranstaltungForm>();
        cut.Find("#event-start").Change("2026-03-29T02:30");
        cut.Find("#event-end").Change("2026-03-29T03:30");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Contains("Europe/Berlin", cut.Find("[role=alert]").TextContent));
        Assert.Empty(runtime.Calls);

        cut.Find("#event-start").Change("2026-10-25T02:30");
        cut.Find("#event-end").Change("2026-10-25T02:45");
        Assert.Equal(2, cut.FindAll("select").Count);
        Save(cut);
        cut.WaitForAssertion(() => Assert.Contains("Wählen Sie für Beginn", cut.Markup));
        Assert.Empty(runtime.Calls);

        cut.Find("#event-start-offset").Change("02:00");
        cut.Find("#event-end-offset").Change("01:00");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Contains($"/veranstaltungen/{eventId:D}", context.Services.GetRequiredService<NavigationManager>().Uri));
        var request = Assert.Single(runtime.Calls, call => call.Method == "POST");
        using var payload = JsonDocument.Parse(request.Body!);
        Assert.Equal(TimeSpan.FromHours(2), DateTimeOffset.Parse(payload.RootElement.GetProperty("startzeitpunkt").GetString()!).Offset);
        Assert.Equal(TimeSpan.FromHours(1), DateTimeOffset.Parse(payload.RootElement.GetProperty("endzeitpunkt").GetString()!).Offset);
    }

    [Fact]
    public async Task MissingStartTimeIsRejectedWithoutSendingAnApiWrite()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime();
        ConfigureServices(context, runtime);

        var cut = context.Render<VeranstaltungForm>();
        Save(cut);

        cut.WaitForAssertion(() => Assert.Contains("Geben Sie für Beginn ein gültiges Datum und eine Uhrzeit ein.", cut.Find("[role=alert]").TextContent));
        Assert.Empty(runtime.Calls);
    }

    [Fact]
    public async Task EndBeforeStartShowsServerValidationErrorWithoutRepeatingWrite()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime(Response(400, "{\"title\":\"Das Ende muss nach dem Beginn liegen.\"}"));
        ConfigureServices(context, runtime);

        var cut = context.Render<VeranstaltungForm>();
        cut.Find("#event-start").Change("2026-06-01T12:00");
        cut.Find("#event-end").Change("2026-06-01T11:00");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Contains("Das Ende muss nach dem Beginn liegen.", cut.Find("[role=alert]").TextContent));
        Assert.Single(runtime.Calls, call => call.Method == "POST");
        Assert.DoesNotContain("/veranstaltungen/", context.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnclearCreationOffersStatusCheckWithoutRetryingTheCreate()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime(
            Response(202, "{\"vorgang\":{\"zustand\":\"unklar\"},\"veranstaltung\":null}"),
            Response(200, "{\"vorgangskennung\":\"00000000-0000-0000-0000-000000000001\",\"art\":\"veranstaltung\",\"zustand\":\"abgelehnt\",\"ressourcenId\":null,\"fehlercode\":null}"));
        ConfigureServices(context, runtime);

        var cut = context.Render<VeranstaltungForm>();
        cut.Find("#event-start").Change("2026-06-01T10:00");
        cut.Find("#event-end").Change("2026-06-01T12:00");
        Save(cut);

        cut.WaitForAssertion(() => Assert.Contains("Prüfen Sie den Vorgang", cut.Markup));
        Assert.Equal(1, runtime.Calls.Count(call => call.Method == "POST"));
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Anlagevorgang prüfen").Click();

        cut.WaitForAssertion(() => Assert.Contains("Abgelehnt", cut.Markup));
        Assert.Single(runtime.Calls, call => call.Method == "POST");
        var statusCheck = Assert.Single(runtime.Calls, call => call.Method == "GET");
        Assert.StartsWith("/api/veranstaltungsanlagen/", statusCheck.Path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StaleUpdateOffersAnExplicitReloadWithoutAutomaticallyReplacingFormValues()
    {
        var eventId = Guid.NewGuid();
        var runtime = new FakeJsRuntime(
            Response(200, JsonSerializer.Serialize(Event(eventId, "Konzert", "Geplant", "v1"))),
            Response(409, "{\"title\":\"Die Veranstaltung wurde zwischenzeitlich geändert.\"}"),
            Response(200, JsonSerializer.Serialize(Event(eventId, "Neuer Stand", "Geplant", "v2"))));
        await using var context = new BunitContext();
        ConfigureServices(context, runtime);

        var cut = context.Render<VeranstaltungForm>(parameters => parameters.Add(component => component.Id, eventId));
        cut.WaitForAssertion(() => Assert.Contains("Konzert", cut.Markup));
        Save(cut);

        cut.WaitForAssertion(() => Assert.Contains("Aktuellen Stand neu laden", cut.Markup));
        Assert.Equal(1, runtime.Calls.Count(call => call.Method == "GET"));
        Assert.Equal(1, runtime.Calls.Count(call => call.Method == "PUT"));

        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Aktuellen Stand neu laden").Click();

        cut.WaitForAssertion(() => Assert.Contains("Neuer Stand", cut.Markup));
        Assert.Equal(2, runtime.Calls.Count(call => call.Method == "GET"));
        var updateRequest = Assert.Single(runtime.Calls, call => call.Method == "PUT");
        using var update = JsonDocument.Parse(updateRequest.Body!);
        Assert.Equal("v1", update.RootElement.GetProperty("version").GetString());
    }

    private static void Save(IRenderedComponent<VeranstaltungForm> cut) =>
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Speichern").Click();

    private static void ConfigureServices(BunitContext context, FakeJsRuntime runtime)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, "Sandienstverantwortlicher")], "test");
        context.Services.AddMudServices();
        context.Services.AddAuthorizationCore();
        context.Services.AddSingleton<IAuthorizationService, TestAuthorizationService>();
        context.Services.AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider(new ClaimsPrincipal(identity)));
        context.Services.AddCascadingAuthenticationState();
        context.Services.AddSingleton<IJSRuntime>(runtime);
        context.Services.AddScoped<ApiClient>();
        context.Services.AddScoped<VeranstaltungenApi>();
    }

    private static object Event(Guid id, string name, string status, string version) => new
    {
        id,
        name,
        startzeitpunkt = "2026-06-01T10:00:00+02:00",
        endzeitpunkt = "2026-06-01T12:00:00+02:00",
        ort = "Berlin",
        auftraggeber = "Organisation",
        status,
        version
    };

    private static string Response(int statusCode, string body) =>
        JsonSerializer.Serialize(new { statusCode, contentType = "application/json", body });

    private sealed class TestAuthenticationStateProvider(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(principal));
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
            if (identifier != "sanAppApi.send")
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
