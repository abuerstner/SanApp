using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class UnassignMedicalDeviceFromVehicleCommandValidator : AbstractValidator<UnassignMedicalDeviceFromVehicleCommand>
{
    public UnassignMedicalDeviceFromVehicleCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.MedicalDeviceId).NotEmpty();
    }
}