using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class RecordVehicleTripCommandValidator : AbstractValidator<RecordVehicleTripCommand>
{
    public RecordVehicleTripCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.EndedAt).GreaterThan(command => command.StartedAt)
            .WithMessage("Das Fahrtende muss nach dem Fahrtbeginn liegen.");
        RuleFor(command => command.EndMileage).GreaterThanOrEqualTo(0)
            .WithMessage("Der Endkilometerstand darf nicht negativ sein.");
        RuleFor(command => command.Driver).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(1000);
    }
}