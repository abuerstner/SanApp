using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class UpdateMedicalDeviceWarningSettingsCommandValidator
    : AbstractValidator<UpdateMedicalDeviceWarningSettingsCommand>
{
    public UpdateMedicalDeviceWarningSettingsCommandValidator()
    {
        RuleFor(command => command.WarningMonths)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Die Vorwarnzeit darf nicht negativ sein.");
        RuleFor(command => command.DefaultInspectionIntervalMonths)
            .GreaterThan(0)
            .WithMessage("Das Standardprüfintervall muss mindestens einen Monat betragen.");
    }
}