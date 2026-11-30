using Cortex.Mediator.Commands;
using Cortex.Mediator.Queries;
using FluentValidation;
using SanApp.Application.Operations;
using SanApp.Domain.Events;

namespace SanApp.Application.Events;

public sealed record VeranstaltungDaten(
    string Name,
    DateTimeOffset Startzeitpunkt,
    DateTimeOffset Endzeitpunkt,
    string Ort,
    string Auftraggeber);

public sealed record VeranstaltungResponse(
    Guid Id,
    string Name,
    DateTimeOffset Startzeitpunkt,
    DateTimeOffset Endzeitpunkt,
    string Ort,
    string Auftraggeber,
    string Status,
    string Version);

public interface IVeranstaltungRepository
{
    Task<IReadOnlyList<VeranstaltungResponse>> ListAsync(IReadOnlyCollection<string> roles, CancellationToken cancellationToken);
    Task<VeranstaltungResponse?> GetAsync(Guid id, IReadOnlyCollection<string> roles, CancellationToken cancellationToken);
    Task<VeranstaltungResponse> CreateAsync(Guid operationId, VeranstaltungDaten daten, CancellationToken cancellationToken);
    Task<VeranstaltungResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<VeranstaltungResponse?> UpdateAsync(Guid id, VeranstaltungDaten daten, string version, CancellationToken cancellationToken);
    Task<VeranstaltungResponse?> ChangeStatusAsync(Guid id, VeranstaltungStatus status, string version, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, string version, CancellationToken cancellationToken);
}

public sealed record GetVeranstaltungenQuery(IReadOnlyCollection<string> Roles) : IQuery<IReadOnlyList<VeranstaltungResponse>>;
public sealed record GetVeranstaltungQuery(Guid Id, IReadOnlyCollection<string> Roles) : IQuery<VeranstaltungResponse?>;
public sealed record GetVeranstaltungsCreationStatusQuery(Guid OperationId) : IQuery<EventCreationStatus>;
public sealed record EventCreationStatus(Guid OperationId, CreationOperationState State, string? ResourceId = null, string? ErrorCode = null, bool WasExisting = false);
public sealed record CreateVeranstaltungCommand(
    Guid OperationId,
    string RequestFingerprint,
    string? InitialStatus,
    VeranstaltungDaten Daten)
    : ICommand<EventCreationStatus>, ICreationOperationReservationRequired;
public sealed record UpdateVeranstaltungCommand(Guid Id, VeranstaltungDaten Daten, string Version) : ICommand<VeranstaltungResponse?>;
public sealed record ChangeVeranstaltungStatusCommand(Guid Id, VeranstaltungStatus Status, string Version) : ICommand<VeranstaltungResponse?>;
public sealed record DeleteVeranstaltungCommand(Guid Id, string Version) : ICommand<bool>;

public sealed class UpdateVeranstaltungCommandValidator : AbstractValidator<UpdateVeranstaltungCommand>
{
    public UpdateVeranstaltungCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Version).NotEmpty().WithMessage("Die Änderungsversion ist erforderlich.");
    }
}

public sealed class ChangeVeranstaltungStatusCommandValidator : AbstractValidator<ChangeVeranstaltungStatusCommand>
{
    public ChangeVeranstaltungStatusCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Version).NotEmpty().WithMessage("Die Änderungsversion ist erforderlich.");
        RuleFor(command => command.Status).IsInEnum().WithMessage("Der Veranstaltungsstatus ist unbekannt.");
    }
}

public sealed class DeleteVeranstaltungCommandValidator : AbstractValidator<DeleteVeranstaltungCommand>
{
    public DeleteVeranstaltungCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Version).NotEmpty().WithMessage("Die Änderungsversion ist erforderlich.");
    }
}

public sealed class VeranstaltungDatenValidator : AbstractValidator<VeranstaltungDaten>
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public VeranstaltungDatenValidator()
    {
        RuleFor(data => data.Name).NotEmpty().WithMessage("Geben Sie einen Namen ein.");
        RuleFor(data => data.Ort).NotEmpty().WithMessage("Geben Sie einen Ort ein.");
        RuleFor(data => data.Auftraggeber).NotEmpty().WithMessage("Geben Sie einen Auftraggeber ein.");
        RuleFor(data => data.Startzeitpunkt).Must(value => value != default && IsValidBerlinDateTime(value)).WithMessage("Die Startzeit ist keine gültige Berliner Ortszeit mit passendem UTC-Offset.");
        RuleFor(data => data.Endzeitpunkt).Must(value => value != default && IsValidBerlinDateTime(value)).WithMessage("Die Endzeit ist keine gültige Berliner Ortszeit mit passendem UTC-Offset.");
        RuleFor(data => data)
            .Must(data => data.Endzeitpunkt > data.Startzeitpunkt)
            .WithMessage("Das Ende muss nach dem Start liegen.");
    }

    private static bool IsValidBerlinDateTime(DateTimeOffset value)
    {
        var local = DateTime.SpecifyKind(value.DateTime, DateTimeKind.Unspecified);
        if (Berlin.IsInvalidTime(local))
        {
            return false;
        }

        var validOffsets = Berlin.IsAmbiguousTime(local)
            ? Berlin.GetAmbiguousTimeOffsets(local)
            : [Berlin.GetUtcOffset(local)];
        return validOffsets.Contains(value.Offset);
    }
}

public sealed class GetVeranstaltungenHandler(IVeranstaltungRepository repository)
    : IQueryHandler<GetVeranstaltungenQuery, IReadOnlyList<VeranstaltungResponse>>
{
    public Task<IReadOnlyList<VeranstaltungResponse>> Handle(GetVeranstaltungenQuery query, CancellationToken cancellationToken) =>
        repository.ListAsync(query.Roles, cancellationToken);
}

public sealed class GetVeranstaltungHandler(IVeranstaltungRepository repository)
    : IQueryHandler<GetVeranstaltungQuery, VeranstaltungResponse?>
{
    public Task<VeranstaltungResponse?> Handle(GetVeranstaltungQuery query, CancellationToken cancellationToken) =>
        repository.GetAsync(query.Id, query.Roles, cancellationToken);
}

public sealed class GetVeranstaltungsCreationStatusHandler(ICreationOperationStore operations)
    : IQueryHandler<GetVeranstaltungsCreationStatusQuery, EventCreationStatus>
{
    public async Task<EventCreationStatus> Handle(GetVeranstaltungsCreationStatusQuery query, CancellationToken cancellationToken)
    {
        var operation = await operations.GetAsync(CreationOperationTypes.Event, query.OperationId, cancellationToken);
        return operation is null
            ? new EventCreationStatus(query.OperationId, CreationOperationState.Unknown)
            : ToStatus(operation, wasExisting: true);
    }

    internal static EventCreationStatus ToStatus(CreationOperationStatus operation, bool wasExisting) => new(
        operation.OperationId,
        operation.State == CreationOperationState.InProgress ? CreationOperationState.Unknown : operation.State,
        operation.ResourceId,
        operation.ErrorCode,
        wasExisting);
}

public sealed class CreateVeranstaltungHandler(
    IVeranstaltungRepository repository,
    ICreationOperationStore operations,
    IValidator<VeranstaltungDaten> validator)
    : ICommandHandler<CreateVeranstaltungCommand, EventCreationStatus>
{
    public async Task<EventCreationStatus> Handle(CreateVeranstaltungCommand command, CancellationToken cancellationToken)
    {
        if (command.OperationId == Guid.Empty || string.IsNullOrWhiteSpace(command.RequestFingerprint))
        {
            throw new ValidationException("Die Vorgangskennung ist ungültig.");
        }

        var reservation = await operations.ReserveAsync(
            CreationOperationTypes.Event,
            command.OperationId,
            cancellationToken,
            command.RequestFingerprint);
        if (!reservation.IsNew)
        {
            return GetVeranstaltungsCreationStatusHandler.ToStatus(reservation.Status, wasExisting: true);
        }

        try
        {
            if (!string.Equals(command.InitialStatus, "In Planung", StringComparison.Ordinal))
            {
                throw new ValidationException("Neue Veranstaltungen müssen mit 'In Planung' angelegt werden.");
            }

            await validator.ValidateAndThrowAsync(command.Daten, cancellationToken);
        }
        catch (ValidationException)
        {
            await operations.RejectAsync(CreationOperationTypes.Event, command.OperationId, "INVALID_REQUEST", cancellationToken);
            throw;
        }

        var created = await repository.CreateAsync(command.OperationId, command.Daten, cancellationToken);
        return new EventCreationStatus(command.OperationId, CreationOperationState.Succeeded, created.Id.ToString("D"));
    }
}

public sealed class UpdateVeranstaltungHandler(
    IVeranstaltungRepository repository,
    IValidator<VeranstaltungDaten> validator)
    : ICommandHandler<UpdateVeranstaltungCommand, VeranstaltungResponse?>
{
    public async Task<VeranstaltungResponse?> Handle(UpdateVeranstaltungCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command.Daten, cancellationToken);
        return await repository.UpdateAsync(command.Id, command.Daten, command.Version, cancellationToken);
    }
}

public sealed class ChangeVeranstaltungStatusHandler(IVeranstaltungRepository repository)
    : ICommandHandler<ChangeVeranstaltungStatusCommand, VeranstaltungResponse?>
{
    public Task<VeranstaltungResponse?> Handle(ChangeVeranstaltungStatusCommand command, CancellationToken cancellationToken) =>
        repository.ChangeStatusAsync(command.Id, command.Status, command.Version, cancellationToken);
}

public sealed class DeleteVeranstaltungHandler(IVeranstaltungRepository repository)
    : ICommandHandler<DeleteVeranstaltungCommand, bool>
{
    public Task<bool> Handle(DeleteVeranstaltungCommand command, CancellationToken cancellationToken) =>
        repository.DeleteAsync(command.Id, command.Version, cancellationToken);
}

public static class VeranstaltungMappings
{
    public static VeranstaltungResponse ToResponse(Veranstaltung eventItem) => new(
        eventItem.Id,
        eventItem.Name,
        eventItem.Startzeitpunkt,
        eventItem.Endzeitpunkt,
        eventItem.Ort,
        eventItem.Auftraggeber,
        eventItem.Status switch
        {
            VeranstaltungStatus.InPlanung => "In Planung",
            VeranstaltungStatus.Geplant => "Geplant",
            VeranstaltungStatus.Aktiv => "Aktiv",
            VeranstaltungStatus.Abgeschlossen => "Abgeschlossen",
            VeranstaltungStatus.Abgesagt => "Abgesagt",
            _ => throw new ArgumentOutOfRangeException(nameof(eventItem))
        },
        eventItem.Version);
}
