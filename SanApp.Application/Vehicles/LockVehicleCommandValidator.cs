using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class LockVehicleCommandValidator : AbstractValidator<LockVehicleCommand>
{
    public LockVehicleCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(500);
    }
}