using SanApp.Domain.Common;

namespace SanApp.Domain.MedicalDevices;

public sealed class MedicalDeviceCategory : AggregateRoot
{
    private MedicalDeviceCategory()
    {
    }

    private MedicalDeviceCategory(MedicalDeviceCategoryId id, string name)
    {
        Id = id;
        Name = name.Trim();
        NormalizedName = Name.ToUpperInvariant();
        IsActive = true;
    }

    public MedicalDeviceCategoryId Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public static bool TryCreate(
        MedicalDeviceCategoryId id,
        string? name,
        out MedicalDeviceCategory? category)
    {
        category = null;
        if (id.Value == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return false;
        }

        category = new MedicalDeviceCategory(id, name);
        return true;
    }

    public bool TryUpdate(string? name, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return false;
        }

        Name = name.Trim();
        NormalizedName = Name.ToUpperInvariant();
        IsActive = isActive;
        return true;
    }
}