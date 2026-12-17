using FluentValidation;
using SanApp.Domain.Common;

namespace SanApp.Application.MedicalDevices;

public sealed class UpdateMedicalDeviceCommandValidator : AbstractValidator<UpdateMedicalDeviceCommand>
{
    public UpdateMedicalDeviceCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.SerialNumber).NotEmpty().MaximumLength(100);
        RuleFor(command => command.Manufacturer).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Model).NotEmpty().MaximumLength(150);
        RuleFor(command => command.CategoryId).NotEmpty()
            .WithMessage("Wählen Sie eine gültige Gerätekategorie aus.");
        RuleFor(command => command.AssignmentType).IsInEnum();
        RuleFor(command => command.LocationLabel).NotEmpty().MaximumLength(200);
        RuleFor(command => command.LocationReference).MaximumLength(100);
        RuleFor(command => command.InspectionIntervalMonths).GreaterThan(0)
            .WithMessage("Das Prüfintervall muss mindestens einen Monat betragen.");
        RuleFor(command => command).Must(command =>
                ImageUpload.IsOptionalValid(command.ImageData, command.ImageContentType)
                && (!command.RemoveImage || command.ImageData is null))
            .WithMessage("Das Bild muss ein gültiges JPEG-, PNG- oder WebP-Bild mit höchstens 2 MB sein.");
    }
}