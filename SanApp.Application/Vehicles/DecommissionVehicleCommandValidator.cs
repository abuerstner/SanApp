using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class DecommissionVehicleCommandValidator : AbstractValidator<DecommissionVehicleCommand>
{
    public DecommissionVehicleCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(500);
    }
}