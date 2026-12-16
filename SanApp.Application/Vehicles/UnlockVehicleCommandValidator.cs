using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class UnlockVehicleCommandValidator : AbstractValidator<UnlockVehicleCommand>
{
    public UnlockVehicleCommandValidator() => RuleFor(command => command.VehicleId).NotEmpty();
}