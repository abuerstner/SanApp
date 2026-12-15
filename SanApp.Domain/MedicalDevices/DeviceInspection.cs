namespace SanApp.Domain.MedicalDevices;

public sealed class DeviceInspection
{
    private DeviceInspection()
    {
    }

    internal DeviceInspection(
        Guid id,
        MedicalDeviceId medicalDeviceId,
        int sequence,
        DateOnly inspectionDate,
        string inspectorOrOrganization,
        InspectionOutcome outcome,
        string inspectionTypeAndNotes,
        DateOnly nextInspectionDueDate)
    {
        Id = id;
        MedicalDeviceId = medicalDeviceId;
        Sequence = sequence;
        InspectionDate = inspectionDate;
        InspectorOrOrganization = inspectorOrOrganization;
        Outcome = outcome;
        InspectionTypeAndNotes = inspectionTypeAndNotes;
        NextInspectionDueDate = nextInspectionDueDate;
    }

    public Guid Id { get; private set; }

    public MedicalDeviceId MedicalDeviceId { get; private set; }

    public int Sequence { get; private set; }

    public DateOnly InspectionDate { get; private set; }

    public string InspectorOrOrganization { get; private set; } = string.Empty;

    public InspectionOutcome Outcome { get; private set; }

    public string InspectionTypeAndNotes { get; private set; } = string.Empty;

    public DateOnly NextInspectionDueDate { get; private set; }
}