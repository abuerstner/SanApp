using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record MedicalDeviceCategoryResult(Guid Id, string Name, bool IsActive, string? ImagePath = null)
{
    public static MedicalDeviceCategoryResult From(MedicalDeviceCategory category) => new(
        category.Id.Value,
        category.Name,
        category.IsActive,
        category.ImagePath);
}