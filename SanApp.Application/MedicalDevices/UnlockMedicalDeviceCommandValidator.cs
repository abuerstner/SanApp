using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class UnlockMedicalDeviceCommandValidator : AbstractValidator<UnlockMedicalDeviceCommand>
{
    public UnlockMedicalDeviceCommandValidator() => RuleFor(command => command.Id).NotEmpty();
}