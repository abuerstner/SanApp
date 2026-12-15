using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class UpdateMedicalDeviceCategoryCommandValidator : AbstractValidator<UpdateMedicalDeviceCategoryCommand>
{
    public UpdateMedicalDeviceCategoryCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(100)
            .WithMessage("Geben Sie eine Kategoriebezeichnung mit höchstens 100 Zeichen ein.");
    }
}