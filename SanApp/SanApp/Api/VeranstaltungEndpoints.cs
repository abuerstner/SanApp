using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Cortex.Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SanApp.Application.Events;
using SanApp.Application.Operations;
using SanApp.Domain.Events;

namespace SanApp.Api;

public static class VeranstaltungEndpoints
{
    public static IEndpointRouteBuilder MapVeranstaltungEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/veranstaltungen", async (HttpContext context, IMediator mediator, CancellationToken cancellationToken) =>
        {
            var roles = context.User.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).ToArray();
            var events = await mediator.QueryAsync(new GetVeranstaltungenQuery(roles), cancellationToken);
            return Results.Ok(events);
        }).RequireAuthorization("VeranstaltungLesen");

        endpoints.MapGet("/api/veranstaltungen/{id:guid}", async (
            Guid id,
            HttpContext context,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var roles = context.User.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).ToArray();
            var eventItem = await mediator.QueryAsync(new GetVeranstaltungQuery(id, roles), cancellationToken);
            return eventItem is null ? Results.NotFound() : Results.Ok(eventItem);
        }).RequireAuthorization("VeranstaltungLesen");

        endpoints.MapPost("/api/veranstaltungen", async (
            CreateVeranstaltungRequest request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            if (request.Vorgangskennung == Guid.Empty)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Vorgangskennung), "Die Vorgangskennung ist ungültig.")]);
            }

            var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
            var status = await mediator.SendAsync(
                new CreateVeranstaltungCommand(request.Vorgangskennung, fingerprint, request.Status, request.ToData()),
                cancellationToken);
            var response = ToOperationResponse(status);
            var resource = status.State == CreationOperationState.Succeeded
                && Guid.TryParse(status.ResourceId, out var eventId)
                ? await mediator.QueryAsync(
                    new GetVeranstaltungQuery(eventId, [AuthorizationPolicies.Sandienstverantwortlicher]),
                    cancellationToken)
                : null;
            if (status.State == CreationOperationState.Succeeded && resource is null)
            {
                throw new InvalidOperationException("Der abgeschlossene Veranstaltungsanlagevorgang verweist auf keine Veranstaltung.");
            }

            var result = new CreateVeranstaltungResponse(response, resource);
            if (status.WasExisting)
            {
                return status.State == CreationOperationState.InProgress
                    ? Results.Json(result, statusCode: StatusCodes.Status202Accepted)
                    : Results.Ok(result);
            }

            return status.State == CreationOperationState.Succeeded
                ? Results.Created($"/api/veranstaltungen/{resource!.Id:D}", result)
                : Results.Json(result, statusCode: StatusCodes.Status202Accepted);
        }).RequireAuthorization(AuthorizationPolicies.Sandienstverantwortlicher);

        endpoints.MapGet("/api/veranstaltungsanlagen/{operationId:guid}", async (
            Guid operationId,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var status = await mediator.QueryAsync(new GetVeranstaltungsCreationStatusQuery(operationId), cancellationToken);
            return Results.Ok(ToOperationResponse(status));
        }).RequireAuthorization(AuthorizationPolicies.Sandienstverantwortlicher);

        endpoints.MapPut("/api/veranstaltungen/{id:guid}", async (
            Guid id,
            UpdateVeranstaltungRequest request,
            IValidator<VeranstaltungDaten> validator,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Version))
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Version), "Die Änderungsversion ist erforderlich.")]);
            }

            var data = request.ToData();
            await validator.ValidateAndThrowAsync(data, cancellationToken);
            var updated = await mediator.SendAsync(new UpdateVeranstaltungCommand(id, data, request.Version), cancellationToken);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        }).RequireAuthorization(AuthorizationPolicies.Sandienstverantwortlicher);

        endpoints.MapPatch("/api/veranstaltungen/{id:guid}/status", async (
            Guid id,
            ChangeVeranstaltungStatusRequest request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Version))
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Version), "Die Änderungsversion ist erforderlich.")]);
            }

            if (!TryParseStatus(request.Status, out var status))
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Status), "Der Veranstaltungsstatus ist unbekannt.")]);
            }

            var updated = await mediator.SendAsync(new ChangeVeranstaltungStatusCommand(id, status, request.Version), cancellationToken);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        }).RequireAuthorization(AuthorizationPolicies.VeranstaltungStatusAendern);

        endpoints.MapDelete("/api/veranstaltungen/{id:guid}", async (
            Guid id,
            string? version,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(version))
            {
                throw new ValidationException([new ValidationFailure("version", "Die Änderungsversion ist erforderlich.")]);
            }

            var deleted = await mediator.SendAsync(new DeleteVeranstaltungCommand(id, version), cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization(AuthorizationPolicies.Sandienstverantwortlicher);

        return endpoints;
    }

    private static EventCreationResponse ToOperationResponse(EventCreationStatus status) => new(
        status.OperationId,
        "veranstaltung",
        status.State switch
        {
            CreationOperationState.Succeeded => "erfolgreich",
            CreationOperationState.Rejected => "abgelehnt",
            CreationOperationState.InProgress => "unklar",
            CreationOperationState.Deleted => "geloescht",
            _ => "unklar"
        },
        status.State == CreationOperationState.Deleted ? null : status.ResourceId,
        status.ErrorCode);

    private static bool TryParseStatus(string? value, out VeranstaltungStatus status)
    {
        status = value switch
        {
            "In Planung" => VeranstaltungStatus.InPlanung,
            "Geplant" => VeranstaltungStatus.Geplant,
            "Aktiv" => VeranstaltungStatus.Aktiv,
            "Abgeschlossen" => VeranstaltungStatus.Abgeschlossen,
            "Abgesagt" => VeranstaltungStatus.Abgesagt,
            _ => (VeranstaltungStatus)(-1)
        };
        return Enum.IsDefined(status);
    }
}

public sealed record CreateVeranstaltungRequest(
    Guid Vorgangskennung,
    string? Name,
    DateTimeOffset? Startzeitpunkt,
    DateTimeOffset? Endzeitpunkt,
    string? Ort,
    string? Auftraggeber,
    string? Status)
{
    public VeranstaltungDaten ToData() => new(
        Name ?? string.Empty,
        Startzeitpunkt ?? default,
        Endzeitpunkt ?? default,
        Ort ?? string.Empty,
        Auftraggeber ?? string.Empty);
}

public sealed record UpdateVeranstaltungRequest(
    string? Name,
    DateTimeOffset? Startzeitpunkt,
    DateTimeOffset? Endzeitpunkt,
    string? Ort,
    string? Auftraggeber,
    string? Version)
{
    public VeranstaltungDaten ToData() => new(
        Name ?? string.Empty,
        Startzeitpunkt ?? default,
        Endzeitpunkt ?? default,
        Ort ?? string.Empty,
        Auftraggeber ?? string.Empty);
}

public sealed record ChangeVeranstaltungStatusRequest(string? Status, string? Version);

public sealed record EventCreationResponse(Guid Vorgangskennung, string Art, string Zustand, string? RessourcenId, string? Fehlercode);

public sealed record CreateVeranstaltungResponse(EventCreationResponse Vorgang, VeranstaltungResponse? Veranstaltung);
