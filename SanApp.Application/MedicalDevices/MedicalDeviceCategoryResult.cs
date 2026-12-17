using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record MedicalDeviceCategoryResult(Guid Id, string Name, bool IsActive, string? ImagePath = null)
{
    public bool HasCustomImage { get; init; }

    public static MedicalDeviceCategoryResult From(MedicalDeviceCategory category) => new(
        category.Id.Value,
        category.Name,
        category.IsActive,
        category.ImageData is not null
            ? $"/medical-device-category-images/{category.Id.Value:D}"
            : category.ImagePath)
    {
        HasCustomImage = category.ImageData is not null
    };
}