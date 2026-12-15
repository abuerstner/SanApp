using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class DecommissionMedicalDeviceCommandValidator : AbstractValidator<DecommissionMedicalDeviceCommand>
{
    public DecommissionMedicalDeviceCommandValidator() => RuleFor(command => command.Id).NotEmpty();
}