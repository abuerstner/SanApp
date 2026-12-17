using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class RecordVehicleMileageCommandValidator : AbstractValidator<RecordVehicleMileageCommand>
{
    public RecordVehicleMileageCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.Mileage).GreaterThanOrEqualTo(0)
            .WithMessage("Der Kilometerstand darf nicht negativ sein.");
    }
}