using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class RecordVehicleTripCommandValidator : AbstractValidator<RecordVehicleTripCommand>
{
    public RecordVehicleTripCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.EndedAt).GreaterThan(command => command.StartedAt)
            .WithMessage("Das Fahrtende muss nach dem Fahrtbeginn liegen.");
        RuleFor(command => command.StartMileage).GreaterThanOrEqualTo(0)
            .WithMessage("Der Anfangskilometerstand darf nicht negativ sein.");
        RuleFor(command => command.EndMileage).GreaterThan(command => command.StartMileage)
            .WithMessage("Der Endkilometerstand muss größer als der Anfangskilometerstand sein.");
        RuleFor(command => command.Driver).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(1000);
    }
}