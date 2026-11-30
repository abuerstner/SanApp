namespace SanApp.Client.Services;

public sealed class VeranstaltungenApi(ApiClient apiClient)
{
    public async Task<IReadOnlyList<VeranstaltungResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var events = await apiClient.SendForJsonAsync<VeranstaltungResponse[]>(
            HttpMethod.Get,
            "/api/veranstaltungen",
            cancellationToken: cancellationToken);
        return events ?? throw new InvalidOperationException("Die Veranstaltungsliste fehlt in der API-Antwort.");
    }

    public async Task<VeranstaltungResponse?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await apiClient.SendForJsonAsync<VeranstaltungResponse>(
            HttpMethod.Get,
            $"/api/veranstaltungen/{id:D}",
            cancellationToken: cancellationToken);

    public async Task<CreateVeranstaltungResponse> CreateAsync(
        CreateVeranstaltungRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await apiClient.SendForJsonAsync<CreateVeranstaltungResponse>(
            HttpMethod.Post,
            "/api/veranstaltungen",
            request,
            cancellationToken);
        return response ?? throw new InvalidOperationException("Die API-Antwort zur Veranstaltungsanlage fehlt.");
    }

    public async Task<EventCreationResponse> GetCreationStatusAsync(Guid operationId, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.SendForJsonAsync<EventCreationResponse>(
            HttpMethod.Get,
            $"/api/veranstaltungsanlagen/{operationId:D}",
            cancellationToken: cancellationToken);
        return response ?? throw new InvalidOperationException("Die API-Antwort zum Anlagevorgang fehlt.");
    }

    public async Task<VeranstaltungResponse> UpdateAsync(Guid id, UpdateVeranstaltungRequest request, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.SendForJsonAsync<VeranstaltungResponse>(
            HttpMethod.Put,
            $"/api/veranstaltungen/{id:D}",
            request,
            cancellationToken);
        return response ?? throw new InvalidOperationException("Die API-Antwort zur Veranstaltungsänderung fehlt.");
    }

    public async Task<VeranstaltungResponse> ChangeStatusAsync(Guid id, string status, string version, CancellationToken cancellationToken = default)
    {
        var response = await apiClient.SendForJsonAsync<VeranstaltungResponse>(
            HttpMethod.Patch,
            $"/api/veranstaltungen/{id:D}/status",
            new ChangeVeranstaltungStatusRequest(status, version),
            cancellationToken);
        return response ?? throw new InvalidOperationException("Die API-Antwort zur Statusänderung fehlt.");
    }

    public Task DeleteAsync(Guid id, string version, CancellationToken cancellationToken = default) =>
        apiClient.SendAsync(
            HttpMethod.Delete,
            $"/api/veranstaltungen/{id:D}?version={Uri.EscapeDataString(version)}",
            cancellationToken: cancellationToken);
}

public sealed record VeranstaltungResponse(
    Guid Id,
    string Name,
    DateTimeOffset Startzeitpunkt,
    DateTimeOffset Endzeitpunkt,
    string Ort,
    string Auftraggeber,
    string Status,
    string Version);

public sealed record CreateVeranstaltungRequest(
    Guid Vorgangskennung,
    string? Name,
    DateTimeOffset? Startzeitpunkt,
    DateTimeOffset? Endzeitpunkt,
    string? Ort,
    string? Auftraggeber,
    string? Status);

public sealed record UpdateVeranstaltungRequest(
    string? Name,
    DateTimeOffset? Startzeitpunkt,
    DateTimeOffset? Endzeitpunkt,
    string? Ort,
    string? Auftraggeber,
    string? Version);

public sealed record ChangeVeranstaltungStatusRequest(string? Status, string? Version);
public sealed record EventCreationResponse(Guid Vorgangskennung, string Art, string Zustand, string? RessourcenId, string? Fehlercode);
public sealed record CreateVeranstaltungResponse(EventCreationResponse Vorgang, VeranstaltungResponse? Veranstaltung);
