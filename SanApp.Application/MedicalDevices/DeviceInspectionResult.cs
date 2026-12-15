using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record DeviceInspectionResult(
    Guid Id,
    DateOnly InspectionDate,
    string InspectorOrOrganization,
    InspectionOutcome Outcome,
    string InspectionTypeAndNotes,
    DateOnly NextInspectionDueDate)
{
    public static DeviceInspectionResult From(DeviceInspection inspection) => new(
        inspection.Id,
        inspection.InspectionDate,
        inspection.InspectorOrOrganization,
        inspection.Outcome,
        inspection.InspectionTypeAndNotes,
        inspection.NextInspectionDueDate);
}