using FluentValidation;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed class RecordVehicleMaintenanceCommandValidator : AbstractValidator<RecordVehicleMaintenanceCommand>
{
    public RecordVehicleMaintenanceCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.Type).IsInEnum();
        RuleFor(command => command.Workshop).NotEmpty().MaximumLength(200);
        RuleFor(command => command.MileageAtRecord).GreaterThanOrEqualTo(0)
            .WithMessage("Der Kilometerstand darf nicht negativ sein.");
        RuleFor(command => command.OutcomeAndNotes).NotEmpty().MaximumLength(2000);
        RuleFor(command => command)
            .Must(command => command.Type == VehicleMaintenanceType.Repair
                ? command.NextDueDate is null
                : command.NextDueDate is { } nextDueDate && nextDueDate > command.PerformedDate)
            .WithMessage("Das nächste Fälligkeitsdatum muss nach dem Datum des Eintrags liegen.");
    }
}