using System.Security.Claims;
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

public sealed class VeranstaltungReadEndpointTests
{
    [Fact]
    public async Task ReadEndpointsRequireAuthenticationAndHideInvisibleEvents()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var eventId = Guid.NewGuid();
        repository.Setup(events => events.GetAsync(
                eventId,
                It.Is<IReadOnlyCollection<string>>(roles => roles.SequenceEqual(new[] { "Helfer" })),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((VeranstaltungResponse?)null);

        await using var app = await CreateApplicationAsync(repository.Object, cancellationToken);
        var client = CreateClient(app);

        var anonymousResponse = await client.GetAsync("/api/veranstaltungen", cancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/veranstaltungen/{eventId:D}");
        request.Headers.Add("X-Test-Role", "Helfer");
        var hiddenResponse = await client.SendAsync(request, cancellationToken);

        Assert.Equal(System.Net.HttpStatusCode.NotFound, hiddenResponse.StatusCode);
        repository.VerifyAll();
    }

    [Fact]
    public async Task HelperOverviewPassesCurrentRolesToTheReadQuery()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        IReadOnlyList<VeranstaltungResponse> expected =
        [
            new(Guid.NewGuid(), "Geplantes Konzert", new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
                new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)), "Berlin", "Organisation", "Geplant", "v1")
        ];
        repository.Setup(events => events.ListAsync(
                It.Is<IReadOnlyCollection<string>>(roles => roles.SequenceEqual(new[] { "Helfer" })),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        await using var app = await CreateApplicationAsync(repository.Object, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/veranstaltungen");
        request.Headers.Add("X-Test-Role", "Helfer");
        var response = await CreateClient(app).SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        using var document = JsonDocument.Parse(body);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Geplant", document.RootElement[0].GetProperty("status").GetString());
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

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        return client;
    }
}
