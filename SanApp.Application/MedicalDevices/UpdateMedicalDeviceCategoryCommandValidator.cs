using FluentValidation;
using SanApp.Domain.Common;

namespace SanApp.Application.MedicalDevices;

public sealed class UpdateMedicalDeviceCategoryCommandValidator : AbstractValidator<UpdateMedicalDeviceCategoryCommand>
{
    public UpdateMedicalDeviceCategoryCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(100)
            .WithMessage("Geben Sie eine Kategoriebezeichnung mit höchstens 100 Zeichen ein.");
        RuleFor(command => command).Must(command => ImageUpload.IsValid(command.ImageData, command.ImageContentType))
            .WithMessage("Das Defaultbild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.");
    }
}