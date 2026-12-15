using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class CreateMedicalDeviceCategoryCommandValidator : AbstractValidator<CreateMedicalDeviceCategoryCommand>
{
    public CreateMedicalDeviceCategoryCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(100)
            .WithMessage("Geben Sie eine Kategoriebezeichnung mit höchstens 100 Zeichen ein.");
    }
}