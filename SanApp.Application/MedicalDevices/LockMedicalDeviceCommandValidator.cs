using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class LockMedicalDeviceCommandValidator : AbstractValidator<LockMedicalDeviceCommand>
{
    public LockMedicalDeviceCommandValidator() => RuleFor(command => command.Id).NotEmpty();
}