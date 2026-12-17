using FluentValidation;

namespace SanApp.Application.Vehicles;

public sealed class AssignMedicalDeviceToVehicleCommandValidator : AbstractValidator<AssignMedicalDeviceToVehicleCommand>
{
    public AssignMedicalDeviceToVehicleCommandValidator()
    {
        RuleFor(command => command.VehicleId).NotEmpty();
        RuleFor(command => command.MedicalDeviceId).NotEmpty();
    }
}