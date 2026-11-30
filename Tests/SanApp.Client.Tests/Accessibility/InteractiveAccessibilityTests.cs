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
using SanApp.Client.Pages.Users;
using SanApp.Client.Services;
using SanApp.Components.Layout;

namespace SanApp.Client.Tests.Accessibility;

public sealed class InteractiveAccessibilityTests
{
    [Fact]
    public async Task EventFormHasAssociatedLabelsAndExplainsTimeInputAndErrors()
    {
        await using var context = new BunitContext();
        ConfigureCommonServices(context, new FakeJsRuntime());
        context.Services.AddScoped<VeranstaltungenApi>();

        var cut = context.Render<VeranstaltungForm>();

        Assert.Equal("Beginn (Europe/Berlin)", cut.Find("label[for='event-start']").TextContent.Trim());
        Assert.Equal("Ende (Europe/Berlin)", cut.Find("label[for='event-end']").TextContent.Trim());
        Assert.Equal("event-start-help", cut.Find("#event-start").GetAttribute("aria-describedby"));
        Assert.Equal("event-end-help", cut.Find("#event-end").GetAttribute("aria-describedby"));
        Assert.Contains("Speichern", cut.Find("button").TextContent);
    }

    [Fact]
    public async Task NavigationToggleAndUnavailableModulesHaveAccessibleKeyboardSemantics()
    {
        await using var context = new BunitContext();
        ConfigureCommonServices(context, new FakeJsRuntime());

        var cut = context.Render<NavMenu>();
        var toggle = cut.Find("input[type='checkbox']");

        Assert.Equal("Navigation menu", toggle.GetAttribute("title"));
        Assert.NotEqual("-1", toggle.GetAttribute("tabindex"));
        Assert.Equal(3, cut.FindAll("span[aria-disabled='true']").Count);
        Assert.DoesNotContain(cut.FindAll("a"), link => link.TextContent.Contains("nicht verfügbar", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task EventOverviewUsesNamedTableAndKeyboardReachableActions()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime();
        ConfigureCommonServices(context, runtime);
        context.Services.AddScoped<VeranstaltungenApi>();

        var cut = context.Render<Veranstaltungen>();
        cut.WaitForAssertion(() => Assert.Contains("table", cut.Markup));

        var table = cut.Find("table");
        Assert.Equal("Veranstaltungen", cut.Find("[aria-label='Veranstaltungen']").GetAttribute("aria-label"));
        Assert.Equal(["Veranstaltung", "Beginn", "Ende", "Ort", "Status", "Details"],
            table.QuerySelectorAll("th[scope='col']").Select(header => header.TextContent.Trim()));
        var detailsLink = cut.Find($"a[href='/veranstaltungen/{runtime.EventId:D}']");
        Assert.Equal("Öffnen", detailsLink.TextContent.Trim());
        Assert.NotEqual("-1", detailsLink.GetAttribute("tabindex"));
    }

    [Fact]
    public async Task EventDetailsGroupsInformationAndAnnouncesStatusConflict()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime { RejectStatusChange = true };
        ConfigureCommonServices(context, runtime);
        context.Services.AddScoped<VeranstaltungenApi>();
        var eventId = runtime.EventId;

        var cut = context.Render<VeranstaltungDetails>(parameters => parameters.Add(page => page.Id, eventId));
        cut.WaitForAssertion(() => Assert.Contains("Veranstaltungsdetails", cut.Markup));

        Assert.Equal("Veranstaltungsdetails", cut.Find("dl").GetAttribute("aria-label"));
        Assert.Equal("Konzert", cut.Find("#event-details-heading").TextContent);
        var nextStatus = cut.FindAll("button").Single(button => button.TextContent.Trim() == "Geplant");
        Assert.NotEqual("-1", nextStatus.GetAttribute("tabindex"));
        nextStatus.Click();

        cut.WaitForAssertion(() => Assert.Contains("Der aktuelle Stand wurde neu geladen.", cut.Find("[role='alert'][aria-live='polite']").TextContent));
        Assert.Single(runtime.Calls.Where(call => call.Method == "PATCH"));
    }

    [Fact]
    public async Task EventFormValidationErrorIsAnnouncedAndFieldsRemainLabeled()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime();
        ConfigureCommonServices(context, runtime);
        context.Services.AddScoped<VeranstaltungenApi>();

        var cut = context.Render<VeranstaltungForm>();
        Assert.Contains(cut.FindAll("label"), label => label.GetAttribute("for") == "event-start");
        Assert.Contains(cut.FindAll("label"), label => label.GetAttribute("for") == "event-end");
        Assert.All(cut.FindAll("input"), input => Assert.NotEqual("-1", input.GetAttribute("tabindex")));
        cut.FindAll("button").Single(button => button.TextContent.Trim() == "Speichern").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.Find("[role='alert'][aria-live='polite']").TextContent));
        Assert.Empty(runtime.Calls);
    }

    [Fact]
    public async Task RestoredSessionDraftUsesStatusSemanticsAndNeverRestoresCredentials()
    {
        await using var context = new BunitContext();
        var runtime = new FakeJsRuntime { RestoreDraft = true };
        ConfigureCommonServices(context, runtime);
        context.Services.AddScoped<UsersApi>();
        context.Services.AddScoped<SessionDrafts>();

        var cut = context.Render<UserAdministration>();
        cut.WaitForAssertion(() => Assert.Contains("Der bestätigte Entwurf wurde wiederhergestellt", cut.Markup));

        Assert.Contains(cut.FindAll("[role='status']"), status => status.TextContent.Contains("Entwurf", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("restored@example.test", cut.Find("#new-user-email").GetAttribute("value"));
        Assert.DoesNotContain("name=\"password\"", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(runtime.Calls, call => call.Method is "POST" or "PUT");
    }

    [Fact]
    public async Task UserAdministrationLabelsEmailAndGroupsRoleChoicesSemantically()
    {
        await using var context = new BunitContext();
        ConfigureCommonServices(context, new FakeJsRuntime());
        context.Services.AddScoped<UsersApi>();
        context.Services.AddScoped<SessionDrafts>();

        var cut = context.Render<UserAdministration>();
        cut.WaitForAssertion(() => Assert.Contains("Benutzerkonto anlegen", cut.Markup));

        var emailInput = cut.Find("#new-user-email");
        Assert.Equal("email", emailInput.GetAttribute("type"));
        Assert.Contains(cut.FindAll("label"), label => label.GetAttribute("for") == "new-user-email"
            && label.TextContent.Contains("E-Mail-Adresse", StringComparison.Ordinal));
        Assert.Contains("Rollen", cut.Find("fieldset.mt-3").TextContent);
        Assert.Contains(cut.FindAll("input[type=checkbox]"), input => !string.IsNullOrWhiteSpace(input.GetAttribute("id")));
        var table = cut.Find("table");
        Assert.Equal(["E-Mail", "Rollen", "Aktivierung", "Aktionen"],
            table.QuerySelectorAll("th[scope='col']").Select(header => header.TextContent.Trim()));
    }

    private static void ConfigureCommonServices(BunitContext context, FakeJsRuntime runtime)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, "Administrator"), new Claim(ClaimTypes.Role, "Sandienstverantwortlicher")], "test");
        context.Services.AddMudServices();
        context.Services.AddAuthorizationCore();
        context.Services.AddSingleton<IAuthorizationService, TestAuthorizationService>();
        context.Services.AddSingleton<AuthenticationStateProvider>(new TestAuthenticationStateProvider(new ClaimsPrincipal(identity)));
        context.Services.AddCascadingAuthenticationState();
        context.Services.AddSingleton<IJSRuntime>(runtime);
        context.Services.AddScoped<ApiClient>();
    }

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

    private sealed class FakeJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (identifier == "sanAppDrafts.readTabProof" && RestoreDraft)
            {
                return ValueTask.FromResult((TValue)(object)new SessionDrafts.DraftDeleteProof(
                    "00000000-0000-0000-0000-000000000002", "test-delete-capability"));
            }

            if (identifier == "sanAppApi.send")
            {
                var arguments = args ?? [];
                var method = arguments[0]?.ToString();
                var path = arguments[1]?.ToString();
                var response = method == "PATCH" && RejectStatusChange
                    ? (409, "{\"title\":\"Die Veranstaltung wurde zwischenzeitlich geändert.\"}")
                    : path == "/api/admin/users"
                        ? (200, "[{\"id\":\"user-1\",\"email\":\"helper@example.test\",\"roles\":[\"Helfer\"],\"rolesVersion\":\"v1\",\"activationState\":\"active\"}]")
                        : path == "/api/veranstaltungen"
                                ? (200, JsonSerializer.Serialize(new[] { EventResponse() }))
                                : path == "/api/formularentwuerfe/00000000-0000-0000-0000-000000000002"
                                    ? (200, "{\"id\":\"00000000-0000-0000-0000-000000000002\",\"formType\":\"benutzer-anlegen\",\"targetId\":null,\"version\":\"v2\",\"updatedAtUtc\":\"2026-01-01T00:00:00Z\",\"expiresAtUtc\":\"2026-01-01T01:00:00Z\",\"fields\":{\"email\":\"restored@example.test\",\"roles\":[\"Helfer\"]}}")
                                : path?.StartsWith("/api/veranstaltungen/", StringComparison.Ordinal) == true
                                ? (200, JsonSerializer.Serialize(EventResponse()))
                                : (200, "{}");
                Calls.Add(new ApiCall(method ?? string.Empty, path ?? string.Empty));
                return ValueTask.FromResult(JsonSerializer.Deserialize<TValue>(JsonSerializer.Serialize(new
                {
                    statusCode = response.Item1,
                    contentType = "application/json",
                    body = response.Item2
                }), new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
            }

            return ValueTask.FromResult(default(TValue)!);
        }

        public Guid EventId { get; } = Guid.NewGuid();
        public bool RejectStatusChange { get; init; }
        public bool RestoreDraft { get; init; }
        public List<ApiCall> Calls { get; } = [];

        private object EventResponse() => new
        {
            id = EventId,
            name = "Konzert",
            startzeitpunkt = "2026-06-01T10:00:00+02:00",
            endzeitpunkt = "2026-06-01T12:00:00+02:00",
            ort = "Berlin",
            auftraggeber = "Organisation",
            status = "In Planung",
            version = "v1"
        };
    }

    private sealed record ApiCall(string Method, string Path);
}
