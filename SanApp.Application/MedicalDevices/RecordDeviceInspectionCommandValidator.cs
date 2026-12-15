using FluentValidation;

namespace SanApp.Application.MedicalDevices;

public sealed class RecordDeviceInspectionCommandValidator : AbstractValidator<RecordDeviceInspectionCommand>
{
    public RecordDeviceInspectionCommandValidator()
    {
        RuleFor(command => command.MedicalDeviceId).NotEmpty();
        RuleFor(command => command.InspectorOrOrganization).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Outcome).IsInEnum();
        RuleFor(command => command.InspectionTypeAndNotes).NotEmpty().MaximumLength(1000);
    }
}