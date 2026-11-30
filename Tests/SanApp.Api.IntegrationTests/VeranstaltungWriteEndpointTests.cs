using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Cortex.Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SanApp.Api;
using SanApp.Application;
using SanApp.Application.Events;
using SanApp.Application.Operations;
using SanApp.Domain.Events;

namespace SanApp.Api.IntegrationTests;

public sealed class VeranstaltungWriteEndpointTests
{
    [Fact]
    public async Task EventCreationReservesBeforeValidationAndReplayDoesNotCreateAgain()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        operations.SetupSequence(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                It.IsAny<CancellationToken>(),
                It.IsAny<string>()))
            .ReturnsAsync(new CreationOperationReservation(
                true,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.InProgress)))
            .ReturnsAsync(new CreationOperationReservation(
                false,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.Succeeded, eventId.ToString("D"))));
        repository.Setup(events => events.CreateAsync(
                operationId,
                It.IsAny<VeranstaltungDaten>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, VeranstaltungDaten data, CancellationToken _) => Response(eventId, data, "version-1"));
        repository.Setup(events => events.GetAsync(
                eventId,
                It.Is<IReadOnlyCollection<string>>(roles => roles.SequenceEqual(new[] { "Sandienstverantwortlicher" })),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response(eventId, ValidData(), "version-1"));

        await using var app = await CreateApplicationAsync(repository.Object, operations.Object, cancellationToken);
        var client = CreateClient(app);
        var body = CreateBody(operationId, "In Planung");
        using var first = JsonRequest(HttpMethod.Post, "/api/veranstaltungen", body, "Sandienstverantwortlicher");
        using var firstResponse = await client.SendAsync(first, cancellationToken);
        var firstResponseBody = await firstResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(firstResponse.StatusCode == HttpStatusCode.Created, $"Expected Created, got {(int)firstResponse.StatusCode}: {firstResponseBody}");

        using var repeat = JsonRequest(HttpMethod.Post, "/api/veranstaltungen", body, "Sandienstverantwortlicher");
        using var repeatResponse = await client.SendAsync(repeat, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, repeatResponse.StatusCode);
        repository.Verify(events => events.CreateAsync(operationId, It.IsAny<VeranstaltungDaten>(), It.IsAny<CancellationToken>()), Times.Once);
        operations.VerifyAll();
        repository.VerifyAll();
    }

    [Fact]
    public async Task CreationRejectsUnknownInitialStatusAndUnauthorizedCaller()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                It.IsAny<CancellationToken>(),
                It.IsAny<string>()))
            .ReturnsAsync(new CreationOperationReservation(
                true,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.InProgress)));
        operations.Setup(store => store.RejectAsync(
                CreationOperationTypes.Event,
                operationId,
                "INVALID_REQUEST",
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await using var app = await CreateApplicationAsync(repository.Object, operations.Object, cancellationToken);
        var client = CreateClient(app);
        using var unauthorized = JsonRequest(HttpMethod.Post, "/api/veranstaltungen", CreateBody(operationId, "In Planung"), null);
        using var unauthorizedResponse = await client.SendAsync(unauthorized, cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedResponse.StatusCode);

        using var invalid = JsonRequest(HttpMethod.Post, "/api/veranstaltungen", CreateBody(operationId, "Geplant"), "Sandienstverantwortlicher");
        using var invalidResponse = await client.SendAsync(invalid, cancellationToken);
        var responseBody = await invalidResponse.Content.ReadAsStringAsync(cancellationToken);
        using var problem = JsonDocument.Parse(responseBody);

        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        Assert.Equal("application/problem+json", invalidResponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Die Anfrage enthält ungültige Angaben.", problem.RootElement.GetProperty("title").GetString());
        repository.VerifyNoOtherCalls();
        operations.VerifyAll();
    }

    [Fact]
    public async Task CreationStatusRequiresResponsibleRoleAndUnknownOperationIsNotReportedAsFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        operations.Setup(store => store.GetAsync(
                CreationOperationTypes.Event,
                operationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreationOperationStatus?)null);

        await using var app = await CreateApplicationAsync(repository.Object, operations.Object, cancellationToken);
        var client = CreateClient(app);
        using var anonymous = await client.GetAsync($"/api/veranstaltungsanlagen/{operationId:D}", cancellationToken);
        using var helperRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/veranstaltungsanlagen/{operationId:D}");
        helperRequest.Headers.Add("X-Test-Role", "Helfer");
        using var helper = await client.SendAsync(helperRequest, cancellationToken);
        using var responsibleRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/veranstaltungsanlagen/{operationId:D}");
        responsibleRequest.Headers.Add("X-Test-Role", "Sandienstverantwortlicher");
        using var responsible = await client.SendAsync(responsibleRequest, cancellationToken);
        using var result = JsonDocument.Parse(await responsible.Content.ReadAsStringAsync(cancellationToken));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, helper.StatusCode);
        Assert.Equal(HttpStatusCode.OK, responsible.StatusCode);
        Assert.Equal("unklar", result.RootElement.GetProperty("zustand").GetString());
        Assert.True(result.RootElement.GetProperty("ressourcenId").ValueKind == JsonValueKind.Null);
        repository.VerifyNoOtherCalls();
        operations.VerifyAll();
    }

    [Fact]
    public async Task MissingAndUnknownStatusValuesAreBadRequestsWithoutRepositoryWrites()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        await using var app = await CreateApplicationAsync(repository.Object, operations.Object, cancellationToken);
        var client = CreateClient(app);

        foreach (var status in new string?[] { null, "", "Unknown" })
        {
            var statusJson = status is null ? "null" : JsonSerializer.Serialize(status);
            using var request = JsonRequest(
                HttpMethod.Patch,
                $"/api/veranstaltungen/{eventId:D}/status",
                $"{{\"status\":{statusJson},\"version\":\"v1\"}}",
                "Einsatzleitung");
            using var response = await client.SendAsync(request, cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }

        repository.VerifyNoOtherCalls();
        operations.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task MissingAndExplicitNullFieldsHaveTheSameRejectedOperationFingerprint()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var fingerprints = new List<string>();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                It.IsAny<CancellationToken>(),
                It.IsAny<string>()))
            .Callback<string, Guid, CancellationToken, string>((_, _, _, fingerprint) => fingerprints.Add(fingerprint))
            .ReturnsAsync((string type, Guid id, CancellationToken _, string _) => fingerprints.Count == 1
                ? new CreationOperationReservation(
                    true,
                    new CreationOperationStatus(type, id, CreationOperationState.InProgress))
                : new CreationOperationReservation(
                    false,
                    new CreationOperationStatus(type, id, CreationOperationState.Rejected, ErrorCode: "INVALID_REQUEST")));
        operations.Setup(store => store.RejectAsync(
                CreationOperationTypes.Event,
                operationId,
                "INVALID_REQUEST",
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await using var app = await CreateApplicationAsync(repository.Object, operations.Object, cancellationToken);
        var client = CreateClient(app);
        var sharedFields = new
        {
            vorgangskennung = operationId,
            startzeitpunkt = new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
            endzeitpunkt = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
            ort = "Berlin",
            auftraggeber = "Organisation",
            status = "In Planung"
        };
        var missingName = JsonSerializer.Serialize(sharedFields);
        var explicitNullName = JsonSerializer.Serialize(new
        {
            sharedFields.vorgangskennung,
            name = (string?)null,
            sharedFields.startzeitpunkt,
            sharedFields.endzeitpunkt,
            sharedFields.ort,
            sharedFields.auftraggeber,
            sharedFields.status
        });
        using var first = JsonRequest(HttpMethod.Post, "/api/veranstaltungen", missingName, "Sandienstverantwortlicher");
        using var firstResponse = await client.SendAsync(first, cancellationToken);
        using var replay = JsonRequest(HttpMethod.Post, "/api/veranstaltungen", explicitNullName, "Sandienstverantwortlicher");
        using var replayResponse = await client.SendAsync(replay, cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
        Assert.Equal(2, fingerprints.Count);
        Assert.Equal(fingerprints[0], fingerprints[1]);
        repository.VerifyNoOtherCalls();
        operations.VerifyAll();
    }

    [Fact]
    public async Task UpdateAndDeleteRequireVersionAndMapStaleVersionToConflict()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        repository.Setup(events => events.UpdateAsync(
                eventId,
                It.IsAny<VeranstaltungDaten>(),
                "stale",
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new VeranstaltungRegelException(
                VeranstaltungFehlercode.VeralteteVersion,
                "Die Veranstaltung wurde zwischenzeitlich geändert."));
        repository.Setup(events => events.DeleteAsync(eventId, "stale", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new VeranstaltungRegelException(
                VeranstaltungFehlercode.VeralteteVersion,
                "Die Veranstaltung wurde zwischenzeitlich geändert."));

        await using var app = await CreateApplicationAsync(repository.Object, operations.Object, cancellationToken);
        var client = CreateClient(app);
        using var missingVersion = JsonRequest(HttpMethod.Put, $"/api/veranstaltungen/{eventId:D}", UpdateBody(null), "Sandienstverantwortlicher");
        using var missingResponse = await client.SendAsync(missingVersion, cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, missingResponse.StatusCode);

        using var staleUpdate = JsonRequest(HttpMethod.Put, $"/api/veranstaltungen/{eventId:D}", UpdateBody("stale"), "Sandienstverantwortlicher");
        using var updateResponse = await client.SendAsync(staleUpdate, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);

        using var staleDelete = new HttpRequestMessage(HttpMethod.Delete, $"/api/veranstaltungen/{eventId:D}?version=stale");
        staleDelete.Headers.Add("X-Test-Role", "Sandienstverantwortlicher");
        using var deleteResponse = await client.SendAsync(staleDelete, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);
        repository.VerifyAll();
        operations.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task KnownButForbiddenStatusTransitionReturnsConflictWithoutChangingTheResource()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        repository.Setup(events => events.ChangeStatusAsync(
                eventId,
                VeranstaltungStatus.InPlanung,
                "version-1",
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new VeranstaltungRegelException(
                VeranstaltungFehlercode.StatuswechselNichtErlaubt,
                "Der angeforderte Statuswechsel ist nicht zulässig."));

        await using var app = await CreateApplicationAsync(repository.Object, operations.Object, cancellationToken);
        using var request = JsonRequest(
            HttpMethod.Patch,
            $"/api/veranstaltungen/{eventId:D}/status",
            "{\"status\":\"In Planung\",\"version\":\"version-1\"}",
            "Einsatzleitung");
        using var response = await CreateClient(app).SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        using var problem = JsonDocument.Parse(body);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Der angeforderte Statuswechsel ist nicht zulässig.", problem.RootElement.GetProperty("title").GetString());
        repository.VerifyAll();
        operations.VerifyNoOtherCalls();
    }

    private static async Task<WebApplication> CreateApplicationAsync(
        IVeranstaltungRepository repository,
        ICreationOperationStore operations,
        CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddApplication();
        builder.Services.AddApplicationSecurity();
        builder.Services.AddSingleton(repository);
        builder.Services.AddSingleton(operations);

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

    private static HttpRequestMessage JsonRequest(HttpMethod method, string path, string body, string? role)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        if (role is not null)
        {
            request.Headers.Add("X-Test-Role", role);
        }

        return request;
    }

    private static string CreateBody(Guid operationId, string status) => JsonSerializer.Serialize(new
    {
        vorgangskennung = operationId,
        name = "Konzert",
        startzeitpunkt = "2026-06-01T10:00:00+02:00",
        endzeitpunkt = "2026-06-01T12:00:00+02:00",
        ort = "Berlin",
        auftraggeber = "Organisation",
        status
    });

    private static string UpdateBody(string? version) => JsonSerializer.Serialize(new
    {
        name = "Konzert",
        startzeitpunkt = "2026-06-01T10:00:00+02:00",
        endzeitpunkt = "2026-06-01T12:00:00+02:00",
        ort = "Berlin",
        auftraggeber = "Organisation",
        version
    });

    private static VeranstaltungDaten ValidData() => new(
        "Konzert",
        new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
        new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
        "Berlin",
        "Organisation");

    private static VeranstaltungResponse Response(Guid id, VeranstaltungDaten data, string version) => new(
        id,
        data.Name,
        data.Startzeitpunkt.ToUniversalTime(),
        data.Endzeitpunkt.ToUniversalTime(),
        data.Ort,
        data.Auftraggeber,
        "In Planung",
        version);

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        return client;
    }
}
