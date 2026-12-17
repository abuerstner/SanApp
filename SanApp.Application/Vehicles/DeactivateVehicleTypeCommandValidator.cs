using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class DeactivateVehicleTypeCommandValidator : AbstractValidator<DeactivateVehicleTypeCommand>
{
    public DeactivateVehicleTypeCommandValidator() => RuleFor(command => command.Id).NotEmpty();
}