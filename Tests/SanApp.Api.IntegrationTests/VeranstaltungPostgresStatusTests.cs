using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SanApp.Api;
using SanApp.Application;
using SanApp.Application.Events;
using SanApp.Application.Operations;
using SanApp.Domain.Events;
using SanApp.Infrastructure.Identity;
using SanApp.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SanApp.Api.IntegrationTests;

public sealed class VeranstaltungPostgresStatusTests
{
    [Fact]
    public async Task PostgreSqlEnforcesAllStatusTransitionsRoleVisibilityAndConcurrentVersions()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = new PostgreSqlBuilder("postgres:18-alpine")
            .WithDatabase("sanapp_event_status")
            .WithUsername("sanapp")
            .WithPassword("test-only-password")
            .Build();
        await database.StartAsync(cancellationToken);

        var options = new DbContextOptionsBuilder<SanAppDbContext>()
            .UseNpgsql(database.GetConnectionString())
            .Options;
        var transitions = Enum.GetValues<VeranstaltungStatus>()
            .SelectMany(from => Enum.GetValues<VeranstaltungStatus>().Select(to => (From: from, To: to)))
            .ToArray();
        var eventIds = transitions.ToDictionary(
            pair => pair,
            _ => Guid.NewGuid());
        var initialVersions = eventIds.Values.ToDictionary(id => id, id => $"v-{id:N}");
        var raceEventId = Guid.NewGuid();
        var events = transitions.Select(pair => Veranstaltung.Reconstitute(
            eventIds[pair],
            $"Event {pair.From} to {pair.To}",
            new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
            "Berlin",
            "Organisation",
            pair.From,
            initialVersions[eventIds[pair]])).ToList();

        await using (var context = new SanAppDbContext(options))
        {
            await context.Database.MigrateAsync(cancellationToken);
            context.Veranstaltungen.AddRange(events);
            context.Veranstaltungen.Add(Veranstaltung.Reconstitute(
                raceEventId,
                "Concurrent event",
                new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
                new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
                "Berlin",
                "Organisation",
                VeranstaltungStatus.InPlanung,
                "race-version"));
            await context.SaveChangesAsync(cancellationToken);
        }

        await using var app = await CreateApplicationAsync(database.GetConnectionString(), cancellationToken);
        var client = CreateClient(app);
        var allowed = new HashSet<(VeranstaltungStatus From, VeranstaltungStatus To)>
        {
            (VeranstaltungStatus.InPlanung, VeranstaltungStatus.Geplant),
            (VeranstaltungStatus.InPlanung, VeranstaltungStatus.Abgesagt),
            (VeranstaltungStatus.Geplant, VeranstaltungStatus.Aktiv),
            (VeranstaltungStatus.Geplant, VeranstaltungStatus.Abgesagt),
            (VeranstaltungStatus.Aktiv, VeranstaltungStatus.Abgeschlossen),
            (VeranstaltungStatus.Aktiv, VeranstaltungStatus.Abgesagt)
        };

        foreach (var transition in transitions)
        {
            var eventId = eventIds[transition];
            var version = initialVersions[eventId];
            using var request = StatusRequest(eventId, transition.To, version, "Einsatzleitung");
            var response = await client.SendAsync(request, cancellationToken);
            var shouldSucceed = allowed.Contains(transition);

            Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.Conflict, response.StatusCode);
            await using var context = new SanAppDbContext(options);
            var saved = await context.Veranstaltungen.AsNoTracking()
                .SingleAsync(item => item.Id == eventId, cancellationToken);
            Assert.Equal(shouldSucceed ? transition.To : transition.From, saved.Status);
            Assert.Equal(shouldSucceed, saved.Version != version);
        }

        using (var helperRequest = new HttpRequestMessage(HttpMethod.Get, "/api/veranstaltungen"))
        {
            helperRequest.Headers.Add("X-Test-Role", "Helfer");
            var helperResponse = await client.SendAsync(helperRequest, cancellationToken);
            var helperEvents = await helperResponse.Content.ReadFromJsonAsync<VeranstaltungResponse[]>(cancellationToken);
            Assert.Equal(HttpStatusCode.OK, helperResponse.StatusCode);
            Assert.NotNull(helperEvents);
            Assert.DoesNotContain(helperEvents, item => item.Status is "In Planung" or "Abgesagt");
        }

        using (var combinedRoleRequest = new HttpRequestMessage(HttpMethod.Get, "/api/veranstaltungen"))
        {
            combinedRoleRequest.Headers.Add("X-Test-Role", "Helfer,Administrator");
            var combinedResponse = await client.SendAsync(combinedRoleRequest, cancellationToken);
            var combinedEvents = await combinedResponse.Content.ReadFromJsonAsync<VeranstaltungResponse[]>(cancellationToken);
            Assert.Equal(HttpStatusCode.OK, combinedResponse.StatusCode);
            Assert.NotNull(combinedEvents);
            Assert.Contains(combinedEvents, item => item.Status == "In Planung");
            Assert.Contains(combinedEvents, item => item.Status == "Geplant");
            Assert.Contains(combinedEvents, item => item.Status == "Aktiv");
            Assert.Contains(combinedEvents, item => item.Status == "Abgeschlossen");
            Assert.Contains(combinedEvents, item => item.Status == "Abgesagt");
        }

        await using (var context = new SanAppDbContext(options))
        {
            var eventIdsByStatus = await context.Veranstaltungen.AsNoTracking()
                .GroupBy(item => item.Status)
                .ToDictionaryAsync(group => group.Key, group => group.Select(item => item.Id).First(), cancellationToken);
            foreach (var status in Enum.GetValues<VeranstaltungStatus>())
            {
                var eventId = eventIdsByStatus[status];
                var helperStatus = status is VeranstaltungStatus.Geplant or VeranstaltungStatus.Aktiv or VeranstaltungStatus.Abgeschlossen
                    ? HttpStatusCode.OK
                    : HttpStatusCode.NotFound;
                using var helperSingle = CreateRequest(HttpMethod.Get, $"/api/veranstaltungen/{eventId:D}", null, "Helfer");
                using var helperSingleResponse = await client.SendAsync(helperSingle, cancellationToken);
                Assert.Equal(helperStatus, helperSingleResponse.StatusCode);

                foreach (var combinedRoles in new[] { "Helfer,Administrator", "Helfer,Einsatzleitung" })
                {
                    using var combinedSingle = CreateRequest(HttpMethod.Get, $"/api/veranstaltungen/{eventId:D}", null, combinedRoles);
                    using var combinedSingleResponse = await client.SendAsync(combinedSingle, cancellationToken);
                    Assert.Equal(HttpStatusCode.OK, combinedSingleResponse.StatusCode);
                }
            }
        }

        using var firstRace = StatusRequest(raceEventId, VeranstaltungStatus.Geplant, "race-version", "Sandienstverantwortlicher");
        using var secondRace = StatusRequest(raceEventId, VeranstaltungStatus.Abgesagt, "race-version", "Sandienstverantwortlicher");
        var raceResponses = await Task.WhenAll(
            client.SendAsync(firstRace, cancellationToken),
            client.SendAsync(secondRace, cancellationToken));
        Assert.Single(raceResponses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(raceResponses, response => response.StatusCode == HttpStatusCode.Conflict);

        await using var finalContext = new SanAppDbContext(options);
        var raceResult = await finalContext.Veranstaltungen.AsNoTracking()
            .SingleAsync(item => item.Id == raceEventId, cancellationToken);
        Assert.True(new[] { VeranstaltungStatus.Geplant, VeranstaltungStatus.Abgesagt }.Contains(raceResult.Status));
        Assert.NotEqual("race-version", raceResult.Version);
    }

    [Fact]
    public async Task PostgreSqlEventCreationReplayDeletionTombstoneAndHelperVisibilityAreConsistent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = new PostgreSqlBuilder("postgres:18-alpine")
            .WithDatabase("sanapp_event_writes")
            .WithUsername("sanapp")
            .WithPassword("test-only-password")
            .Build();
        await database.StartAsync(cancellationToken);
        var options = new DbContextOptionsBuilder<SanAppDbContext>()
            .UseNpgsql(database.GetConnectionString())
            .Options;
        await using (var context = new SanAppDbContext(options))
        {
            await context.Database.MigrateAsync(cancellationToken);
        }

        await using var app = await CreateApplicationAsync(database.GetConnectionString(), cancellationToken, useRealOperationStore: true);
        var client = CreateClient(app);
        foreach (var invalidStatus in new string?[] { null, "", "Unknown", "Geplant", "Aktiv", "Abgeschlossen", "Abgesagt" })
        {
            var invalidOperationId = Guid.NewGuid();
            using var invalidRequest = CreateRequest(
                HttpMethod.Post,
                "/api/veranstaltungen",
                CreateBody(invalidOperationId, invalidStatus),
                "Sandienstverantwortlicher");
            using var invalidResponse = await client.SendAsync(invalidRequest, cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
            await using var verifyContext = new SanAppDbContext(options);
            var rejected = await verifyContext.CreationOperations.AsNoTracking().SingleAsync(
                operation => operation.Type == CreationOperationTypes.Event && operation.OperationId == invalidOperationId,
                cancellationToken);
            Assert.Equal(CreationOperationState.Rejected, rejected.State);
        }

        var rejectedOperationId = Guid.NewGuid();
        using (var firstRejectedRequest = CreateRequest(
                   HttpMethod.Post,
                   "/api/veranstaltungen",
                   CreateBody(rejectedOperationId, "Geplant"),
                   "Sandienstverantwortlicher"))
        using (var firstRejectedResponse = await client.SendAsync(firstRejectedRequest, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, firstRejectedResponse.StatusCode);
        }

        using var rejectedReplayOne = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(rejectedOperationId, "Geplant"),
            "Sandienstverantwortlicher");
        using var rejectedReplayTwo = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(rejectedOperationId, "Geplant"),
            "Sandienstverantwortlicher");
        var rejectedReplays = await Task.WhenAll(
            client.SendAsync(rejectedReplayOne, cancellationToken),
            client.SendAsync(rejectedReplayTwo, cancellationToken));
        Assert.All(rejectedReplays, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

        using var mismatchedRejectedReplay = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(rejectedOperationId, "Unknown"),
            "Sandienstverantwortlicher");
        using var mismatchedRejectedResponse = await client.SendAsync(mismatchedRejectedReplay, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, mismatchedRejectedResponse.StatusCode);
        await using (var verifyRejectedContext = new SanAppDbContext(options))
        {
            var rejected = await verifyRejectedContext.CreationOperations.AsNoTracking().SingleAsync(
                operation => operation.Type == CreationOperationTypes.Event && operation.OperationId == rejectedOperationId,
                cancellationToken);
            Assert.Equal(CreationOperationState.Rejected, rejected.State);
            Assert.Empty(await verifyRejectedContext.Veranstaltungen.AsNoTracking().ToListAsync(cancellationToken));
        }

        foreach (var invalidTimes in new[]
        {
            (Start: "2026-03-29T02:30:00+01:00", End: "2026-03-29T04:00:00+02:00"),
            (Start: "2026-01-15T10:00:00+00:00", End: "2026-01-15T11:00:00+01:00")
        })
        {
            var invalidTimeOperationId = Guid.NewGuid();
            using var invalidTimeRequest = CreateRequest(
                HttpMethod.Post,
                "/api/veranstaltungen",
                CreateBody(invalidTimeOperationId, "In Planung", start: invalidTimes.Start, end: invalidTimes.End),
                "Sandienstverantwortlicher");
            using var invalidTimeResponse = await client.SendAsync(invalidTimeRequest, cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, invalidTimeResponse.StatusCode);
            await using var verifyContext = new SanAppDbContext(options);
            var rejected = await verifyContext.CreationOperations.AsNoTracking().SingleAsync(
                operation => operation.Type == CreationOperationTypes.Event && operation.OperationId == invalidTimeOperationId,
                cancellationToken);
            Assert.Equal(CreationOperationState.Rejected, rejected.State);
        }

        var operationId = Guid.NewGuid();
        using var createRequest = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(operationId, "In Planung"),
            "Sandienstverantwortlicher");
        using var createResponse = await client.SendAsync(createRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createDocument = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(cancellationToken));
        var createdEvent = createDocument.RootElement.GetProperty("veranstaltung");
        var eventId = createdEvent.GetProperty("id").GetGuid();
        var initialVersion = createdEvent.GetProperty("version").GetString();
        Assert.False(string.IsNullOrWhiteSpace(initialVersion));

        using var updateRequest = CreateRequest(
            HttpMethod.Put,
            $"/api/veranstaltungen/{eventId:D}",
            UpdateBody(initialVersion!),
            "Sandienstverantwortlicher");
        using var updateResponse = await client.SendAsync(updateRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        using var updateDocument = JsonDocument.Parse(await updateResponse.Content.ReadAsStringAsync(cancellationToken));
        var updatedVersion = updateDocument.RootElement.GetProperty("version").GetString();
        Assert.NotEqual(initialVersion, updatedVersion);

        using var staleUpdateRequest = CreateRequest(
            HttpMethod.Put,
            $"/api/veranstaltungen/{eventId:D}",
            UpdateBody(initialVersion!),
            "Sandienstverantwortlicher");
        using var staleUpdateResponse = await client.SendAsync(staleUpdateRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleUpdateResponse.StatusCode);

        using var replayRequest = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(operationId, "In Planung"),
            "Sandienstverantwortlicher");
        using var replayResponse = await client.SendAsync(replayRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);

        using var mismatchedReplay = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(operationId, "In Planung", "Changed event name"),
            "Sandienstverantwortlicher");
        using var mismatchResponse = await client.SendAsync(mismatchedReplay, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, mismatchResponse.StatusCode);

        using (var helperListRequest = CreateRequest(HttpMethod.Get, "/api/veranstaltungen", null, "Helfer"))
        using (var helperListResponse = await client.SendAsync(helperListRequest, cancellationToken))
        {
            var helperEvents = await helperListResponse.Content.ReadFromJsonAsync<VeranstaltungResponse[]>(cancellationToken);
            Assert.Equal(HttpStatusCode.OK, helperListResponse.StatusCode);
            Assert.NotNull(helperEvents);
            Assert.DoesNotContain(helperEvents, item => item.Id == eventId);
        }

        using (var helperSingleRequest = CreateRequest(HttpMethod.Get, $"/api/veranstaltungen/{eventId:D}", null, "Helfer"))
        using (var helperSingleResponse = await client.SendAsync(helperSingleRequest, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.NotFound, helperSingleResponse.StatusCode);
        }

        using var statusRequest = StatusRequest(eventId, VeranstaltungStatus.Geplant, updatedVersion!, "Sandienstverantwortlicher");
        using var statusResponse = await client.SendAsync(statusRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);

        using (var visibleSingleRequest = CreateRequest(HttpMethod.Get, $"/api/veranstaltungen/{eventId:D}", null, "Helfer"))
        using (var visibleSingleResponse = await client.SendAsync(visibleSingleRequest, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, visibleSingleResponse.StatusCode);
        }

        var deleteOperationId = Guid.NewGuid();
        using var createForDeleteRequest = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(deleteOperationId, "In Planung"),
            "Sandienstverantwortlicher");
        using var createForDeleteResponse = await client.SendAsync(createForDeleteRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createForDeleteResponse.StatusCode);
        using var deleteDocument = JsonDocument.Parse(await createForDeleteResponse.Content.ReadAsStringAsync(cancellationToken));
        var deletableEvent = deleteDocument.RootElement.GetProperty("veranstaltung");
        var deletableId = deletableEvent.GetProperty("id").GetGuid();
        var deleteVersion = deletableEvent.GetProperty("version").GetString();

        using var deleteRequest = CreateRequest(
            HttpMethod.Delete,
            $"/api/veranstaltungen/{deletableId:D}?version={Uri.EscapeDataString(deleteVersion!)}",
            null,
            "Sandienstverantwortlicher");
        using var deleteResponse = await client.SendAsync(deleteRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var deletedStatusRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/veranstaltungsanlagen/{deleteOperationId:D}",
            null,
            "Sandienstverantwortlicher");
        using var deletedStatusResponse = await client.SendAsync(deletedStatusRequest, cancellationToken);
        using var deletedStatusDocument = JsonDocument.Parse(await deletedStatusResponse.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(HttpStatusCode.OK, deletedStatusResponse.StatusCode);
        Assert.Equal("geloescht", deletedStatusDocument.RootElement.GetProperty("zustand").GetString());

        using var deletedReplayRequest = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(deleteOperationId, "In Planung"),
            "Sandienstverantwortlicher");
        using var deletedReplayResponse = await client.SendAsync(deletedReplayRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, deletedReplayResponse.StatusCode);

        await using var finalContext = new SanAppDbContext(options);
        Assert.Equal(1, await finalContext.Veranstaltungen.CountAsync(cancellationToken));
        var tombstone = await finalContext.CreationOperations.AsNoTracking().SingleAsync(
            operation => operation.Type == CreationOperationTypes.Event && operation.OperationId == deleteOperationId,
            cancellationToken);
        Assert.Equal(CreationOperationState.Deleted, tombstone.State);
        Assert.Null(tombstone.ResourceId);
        Assert.Null(tombstone.RequestFingerprint);

        var raceOperationId = Guid.NewGuid();
        using var raceCreateRequest = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(raceOperationId, "In Planung", "Concurrent event"),
            "Sandienstverantwortlicher");
        using var repeatedRaceCreateRequest = CreateRequest(
            HttpMethod.Post,
            "/api/veranstaltungen",
            CreateBody(raceOperationId, "In Planung", "Concurrent event"),
            "Sandienstverantwortlicher");
        var duplicateCreateResponses = await Task.WhenAll(
            client.SendAsync(raceCreateRequest, cancellationToken),
            client.SendAsync(repeatedRaceCreateRequest, cancellationToken));
        Assert.Contains(duplicateCreateResponses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.All(duplicateCreateResponses, response => Assert.Contains(
            response.StatusCode,
            new[] { HttpStatusCode.Created, HttpStatusCode.OK }));

        using var raceStatusRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/veranstaltungsanlagen/{raceOperationId:D}",
            null,
            "Sandienstverantwortlicher");
        using var raceStatusResponse = await client.SendAsync(raceStatusRequest, cancellationToken);
        using var raceStatusDocument = JsonDocument.Parse(await raceStatusResponse.Content.ReadAsStringAsync(cancellationToken));
        var racedEventId = Guid.Parse(raceStatusDocument.RootElement.GetProperty("ressourcenId").GetString()!);
        Assert.Equal(HttpStatusCode.OK, raceStatusResponse.StatusCode);
        Assert.Equal("erfolgreich", raceStatusDocument.RootElement.GetProperty("zustand").GetString());

        using var racedEventRequest = CreateRequest(
            HttpMethod.Get,
            $"/api/veranstaltungen/{racedEventId:D}",
            null,
            "Sandienstverantwortlicher");
        using var racedEventResponse = await client.SendAsync(racedEventRequest, cancellationToken);
        var racedEvent = await racedEventResponse.Content.ReadFromJsonAsync<VeranstaltungResponse>(cancellationToken);
        Assert.Equal(HttpStatusCode.OK, racedEventResponse.StatusCode);
        Assert.NotNull(racedEvent);
        var raceVersion = racedEvent.Version;

        using var racingDelete = CreateRequest(
            HttpMethod.Delete,
            $"/api/veranstaltungen/{racedEventId:D}?version={Uri.EscapeDataString(raceVersion)}",
            null,
            "Sandienstverantwortlicher");
        using var racingUpdate = CreateRequest(
            HttpMethod.Put,
            $"/api/veranstaltungen/{racedEventId:D}",
            UpdateBody(raceVersion),
            "Sandienstverantwortlicher");
        var writeRaceResponses = await Task.WhenAll(
            client.SendAsync(racingDelete, cancellationToken),
            client.SendAsync(racingUpdate, cancellationToken));
        Assert.Single(writeRaceResponses, response => response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.OK);
        Assert.Single(writeRaceResponses, response => response.StatusCode == HttpStatusCode.Conflict);

        await using var racingRead = new SanAppDbContext(options);
        var raceEvent = await racingRead.CreationOperations.AsNoTracking().SingleAsync(
            operation => operation.Type == CreationOperationTypes.Event && operation.OperationId == raceOperationId,
            cancellationToken);
        if (writeRaceResponses.Any(response => response.StatusCode == HttpStatusCode.NoContent))
        {
            Assert.Equal(CreationOperationState.Deleted, raceEvent.State);
            Assert.Null(await racingRead.Veranstaltungen.AsNoTracking().SingleOrDefaultAsync(item => item.Id == racedEventId, cancellationToken));
        }
        else
        {
            Assert.Equal(CreationOperationState.Succeeded, raceEvent.State);
            Assert.NotNull(await racingRead.Veranstaltungen.AsNoTracking().SingleOrDefaultAsync(item => item.Id == racedEventId, cancellationToken));
        }
    }

    private static async Task<WebApplication> CreateApplicationAsync(
        string connectionString,
        CancellationToken cancellationToken,
        bool useRealOperationStore = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<SanAppDbContext>(options => options.UseNpgsql(connectionString));
        builder.Services.AddApplication();
        builder.Services.AddApplicationSecurity();
        builder.Services.AddScoped<IVeranstaltungRepository, VeranstaltungRepository>();
        if (useRealOperationStore)
        {
            builder.Services.AddScoped<ICreationOperationStore, CreationOperationStore>();
        }
        else
        {
            builder.Services.AddSingleton(MockOperations());
        }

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

    private static ICreationOperationStore MockOperations() =>
        Moq.Mock.Of<ICreationOperationStore>();

    private static HttpRequestMessage StatusRequest(Guid id, VeranstaltungStatus status, string version, string role)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/veranstaltungen/{id:D}/status")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { status = StatusText(status), version }),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.Add("X-Test-Role", role);
        return request;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string path, string? body, string role)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        request.Headers.Add("X-Test-Role", role);
        return request;
    }

    private static string CreateBody(
        Guid operationId,
        string? status,
        string name = "Konzert",
        string start = "2026-06-01T10:00:00+02:00",
        string end = "2026-06-01T12:00:00+02:00") =>
        JsonSerializer.Serialize(new
        {
            vorgangskennung = operationId,
            name,
            startzeitpunkt = start,
            endzeitpunkt = end,
            ort = "Berlin",
            auftraggeber = "Organisation",
            status
        });

    private static string UpdateBody(string version) => JsonSerializer.Serialize(new
    {
        name = "Updated concert",
        startzeitpunkt = "2026-06-01T10:00:00+02:00",
        endzeitpunkt = "2026-06-01T12:00:00+02:00",
        ort = "Berlin",
        auftraggeber = "Organisation",
        version
    });

    private static string StatusText(VeranstaltungStatus status) => status switch
    {
        VeranstaltungStatus.InPlanung => "In Planung",
        VeranstaltungStatus.Geplant => "Geplant",
        VeranstaltungStatus.Aktiv => "Aktiv",
        VeranstaltungStatus.Abgeschlossen => "Abgeschlossen",
        VeranstaltungStatus.Abgesagt => "Abgesagt",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        return client;
    }
}
