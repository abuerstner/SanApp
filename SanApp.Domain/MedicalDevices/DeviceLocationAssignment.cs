namespace SanApp.Domain.MedicalDevices;

public sealed record DeviceLocationAssignment
{
    private DeviceLocationAssignment(DeviceAssignmentType type, string label, string? reference)
    {
        Type = type;
        Label = label;
        Reference = reference;
    }

    public DeviceAssignmentType Type { get; }

    public string Label { get; }

    public string? Reference { get; }

    public static bool TryCreate(
        DeviceAssignmentType type,
        string? label,
        string? reference,
        out DeviceLocationAssignment? assignment)
    {
        assignment = null;
        if (!Enum.IsDefined(type) || string.IsNullOrWhiteSpace(label))
        {
            return false;
        }

        var normalizedReference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        assignment = new DeviceLocationAssignment(type, label.Trim(), normalizedReference);
        return true;
    }
}