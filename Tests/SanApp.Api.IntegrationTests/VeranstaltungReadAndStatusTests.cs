using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SanApp.Api;
using SanApp.Application;
using SanApp.Application.Events;
using SanApp.Application.Operations;
using SanApp.Domain.Events;

namespace SanApp.Api.IntegrationTests;

public sealed class VeranstaltungReadAndStatusTests
{
    [Fact]
    public async Task StatusEndpointRequiresAuthorizedRoleAndVersion()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        await using var app = await CreateApplicationAsync(repository.Object, cancellationToken);
        var client = CreateClient(app);
        var eventId = Guid.NewGuid();

        using var anonymousRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/veranstaltungen/{eventId:D}/status")
        {
            Content = JsonContent("{\"status\":\"Geplant\",\"version\":\"v1\"}")
        };
        var anonymousResponse = await client.SendAsync(anonymousRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var helperRequest = CreateStatusRequest(eventId, "Geplant", "v1", "Helfer");
        var helperResponse = await client.SendAsync(helperRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, helperResponse.StatusCode);

        using var missingVersionRequest = CreateStatusRequest(eventId, "Geplant", null, "Einsatzleitung");
        var missingVersionResponse = await client.SendAsync(missingVersionRequest, cancellationToken);
        var problemBody = await missingVersionResponse.Content.ReadAsStringAsync(cancellationToken);
        using var problem = JsonDocument.Parse(problemBody);

        Assert.Equal(HttpStatusCode.BadRequest, missingVersionResponse.StatusCode);
        Assert.Equal("application/problem+json", missingVersionResponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Die Anfrage enthält ungültige Angaben.", problem.RootElement.GetProperty("title").GetString());
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task StaleStatusVersionIsReturnedAsConflictProblemDetails()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        const string staleVersion = "stale-version";
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.ChangeStatusAsync(
                eventId,
                VeranstaltungStatus.Geplant,
                staleVersion,
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new VeranstaltungRegelException(
                VeranstaltungFehlercode.VeralteteVersion,
                "Die Veranstaltung wurde zwischenzeitlich geändert."));

        await using var app = await CreateApplicationAsync(repository.Object, cancellationToken);
        using var request = CreateStatusRequest(eventId, "Geplant", staleVersion, "Einsatzleitung");
        var response = await CreateClient(app).SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        using var document = JsonDocument.Parse(body);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Die Veranstaltung wurde zwischenzeitlich geändert.", document.RootElement.GetProperty("title").GetString());
        repository.VerifyAll();
    }

    [Fact]
    public async Task OverviewForMultipleRolesPassesTheCompleteRoleSetToTheQuery()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.ListAsync(
                It.Is<IReadOnlyCollection<string>>(roles => roles.Contains("Helfer") && roles.Contains("Einsatzleitung") && roles.Count == 2),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<VeranstaltungResponse>)[]);

        await using var app = await CreateApplicationAsync(repository.Object, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/veranstaltungen");
        request.Headers.Add("X-Test-Role", "Helfer,Einsatzleitung");
        var response = await CreateClient(app).SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync(cancellationToken));
        repository.VerifyAll();
    }

    private static async Task<WebApplication> CreateApplicationAsync(
        IVeranstaltungRepository repository,
        CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddApplication();
        builder.Services.AddApplicationSecurity();
        builder.Services.AddSingleton(repository);
        builder.Services.AddSingleton(Mock.Of<ICreationOperationStore>());

        var app = builder.Build();
        app.UseValidationProblemDetails();
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            if (context.Request.Headers.TryGetValue("X-Test-Role", out var roleHeader))
            {
                var claims = roleHeader.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(role => new Claim(ClaimTypes.Role, role.Trim()))
                    .Append(new Claim(ClaimTypes.NameIdentifier, "test-user"));
                context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
            }

            await next(context);
        });
        app.UseAuthorization();
        app.MapVeranstaltungEndpoints();
        await app.StartAsync(cancellationToken);
        return app;
    }

    private static HttpRequestMessage CreateStatusRequest(Guid eventId, string status, string? version, string? role)
    {
        var versionJson = version is null ? "null" : JsonSerializer.Serialize(version);
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/veranstaltungen/{eventId:D}/status")
        {
            Content = JsonContent($"{{\"status\":{JsonSerializer.Serialize(status)},\"version\":{versionJson}}}")
        };
        if (role is not null)
        {
            request.Headers.Add("X-Test-Role", role);
        }

        return request;
    }

    private static StringContent JsonContent(string json) => new(json, Encoding.UTF8, "application/json");

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        return client;
    }
}
