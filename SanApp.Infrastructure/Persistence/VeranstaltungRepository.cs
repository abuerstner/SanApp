using Microsoft.EntityFrameworkCore;
using SanApp.Application.Events;
using SanApp.Application.Operations;
using SanApp.Application.Users;
using SanApp.Domain.Events;

namespace SanApp.Infrastructure.Persistence;

public sealed class VeranstaltungRepository(SanAppDbContext database) : IVeranstaltungRepository
{
    public async Task<IReadOnlyList<VeranstaltungResponse>> ListAsync(
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken)
    {
        var query = database.Veranstaltungen.AsNoTracking();
        if (roles.Count == 1 && roles.Contains(ApplicationRoles.Helfer, StringComparer.Ordinal))
        {
            query = query.Where(item => item.Status != VeranstaltungStatus.InPlanung
                && item.Status != VeranstaltungStatus.Abgesagt);
        }

        var events = await query.OrderBy(item => item.Startzeitpunkt).ToListAsync(cancellationToken);
        return events.Select(VeranstaltungMappings.ToResponse).ToArray();
    }

    public async Task<VeranstaltungResponse?> GetAsync(
        Guid id,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken)
    {
        var eventItem = await database.Veranstaltungen.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (eventItem is null || !CanRead(eventItem, roles))
        {
            return null;
        }

        return VeranstaltungMappings.ToResponse(eventItem);
    }

    public async Task<VeranstaltungResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var eventItem = await database.Veranstaltungen.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return eventItem is null ? null : VeranstaltungMappings.ToResponse(eventItem);
    }

    public async Task<VeranstaltungResponse> CreateAsync(
        Guid operationId,
        VeranstaltungDaten daten,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await IdentityWriteLock.AcquireAsync(database.Database, cancellationToken);
        var operation = await database.CreationOperations.SingleOrDefaultAsync(
            item => item.Type == CreationOperationTypes.Event && item.OperationId == operationId,
            cancellationToken)
            ?? throw new InvalidOperationException("Der reservierte Veranstaltungsanlagevorgang wurde nicht gefunden.");
        if (operation.State != CreationOperationState.InProgress)
        {
            throw new InvalidOperationException("Der Veranstaltungsanlagevorgang ist nicht mehr ausführbar.");
        }

        var eventItem = Veranstaltung.Create(
            daten.Name,
            daten.Startzeitpunkt,
            daten.Endzeitpunkt,
            daten.Ort,
            daten.Auftraggeber);
        database.Veranstaltungen.Add(eventItem);
        operation.State = CreationOperationState.Succeeded;
        operation.ResourceId = eventItem.Id.ToString("D");
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return VeranstaltungMappings.ToResponse(eventItem);
    }

    public async Task<VeranstaltungResponse?> UpdateAsync(
        Guid id,
        VeranstaltungDaten daten,
        string version,
        CancellationToken cancellationToken)
    {
        var eventItem = await database.Veranstaltungen.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (eventItem is null)
        {
            return null;
        }

        eventItem.AendereDaten(
            daten.Name,
            daten.Startzeitpunkt,
            daten.Endzeitpunkt,
            daten.Ort,
            daten.Auftraggeber,
            version);
        await database.SaveChangesAsync(cancellationToken);
        return VeranstaltungMappings.ToResponse(eventItem);
    }

    public async Task<VeranstaltungResponse?> ChangeStatusAsync(
        Guid id,
        VeranstaltungStatus status,
        string version,
        CancellationToken cancellationToken)
    {
        var eventItem = await database.Veranstaltungen.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (eventItem is null)
        {
            return null;
        }

        eventItem.AendereStatus(status, version);
        await database.SaveChangesAsync(cancellationToken);
        return VeranstaltungMappings.ToResponse(eventItem);
    }

    public async Task<bool> DeleteAsync(Guid id, string version, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await IdentityWriteLock.AcquireAsync(database.Database, cancellationToken);
        var eventItem = await database.Veranstaltungen.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (eventItem is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        eventItem.PruefeLoeschbarkeit(version);
        var operation = await database.CreationOperations.SingleOrDefaultAsync(
            item => item.Type == CreationOperationTypes.Event && item.ResourceId == id.ToString("D"),
            cancellationToken);
        if (operation is not null)
        {
            operation.State = CreationOperationState.Deleted;
            operation.ResourceId = null;
            operation.RequestFingerprint = null;
        }

        database.Veranstaltungen.Remove(eventItem);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static bool CanRead(Veranstaltung eventItem, IReadOnlyCollection<string> roles) =>
        roles.Any(role => role is ApplicationRoles.Administrator
            or ApplicationRoles.Sandienstverantwortlicher
            or ApplicationRoles.Einsatzleitung)
        || (roles.Contains(ApplicationRoles.Helfer, StringComparer.Ordinal)
            && eventItem.Status is VeranstaltungStatus.Geplant or VeranstaltungStatus.Aktiv or VeranstaltungStatus.Abgeschlossen);
}
