using SanApp.Domain.Common;

namespace SanApp.Domain.MedicalDevices;

public sealed class MedicalDeviceCategory : AggregateRoot
{
    private MedicalDeviceCategory()
    {
    }

    private MedicalDeviceCategory(MedicalDeviceCategoryId id, string name, string? imagePath)
    {
        Id = id;
        Name = name.Trim();
        NormalizedName = Name.ToUpperInvariant();
        ImagePath = imagePath;
        IsActive = true;
    }

    public MedicalDeviceCategoryId Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string? ImagePath { get; private set; }

    public byte[]? ImageData { get; private set; }

    public string? ImageContentType { get; private set; }

    public bool IsActive { get; private set; }

    public static bool TryCreate(
        MedicalDeviceCategoryId id,
        string? name,
        out MedicalDeviceCategory? category)
        => TryCreate(id, name, out category, null);

    public static bool TryCreate(
        MedicalDeviceCategoryId id,
        string? name,
        out MedicalDeviceCategory? category,
        string? imagePath)
    {
        category = null;
        if (id.Value == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return false;
        }

        category = new MedicalDeviceCategory(id, name, imagePath);
        return true;
    }

    public static IReadOnlyCollection<MedicalDeviceCategory> CreateDefaultCategories() =>
    [
        CreateDefault("21d2f2c6-53d7-4e16-9b20-000000000101", "Absaugpumpe", "/pictures/Absaugpumpe.jpeg"),
        CreateDefault("21d2f2c6-53d7-4e16-9b20-000000000102", "Beatmungsgerät", "/pictures/Beatmungsgerät.jpeg"),
        CreateDefault("21d2f2c6-53d7-4e16-9b20-000000000103", "EKG/Defi", "/pictures/EKG.jpeg"),
        CreateDefault("21d2f2c6-53d7-4e16-9b20-000000000104", "Pulsoxi", "/pictures/Pulsoxy.jpeg")
    ];

    private static MedicalDeviceCategory CreateDefault(string id, string name, string imagePath) =>
        new(new MedicalDeviceCategoryId(Guid.Parse(id)), name, imagePath);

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

    public bool TrySetImage(byte[]? imageData, string? contentType)
    {
        if (!ImageUpload.IsValid(imageData, contentType))
        {
            return false;
        }

        ImageData = imageData!.ToArray();
        ImageContentType = contentType!.ToLowerInvariant();
        return true;
    }
}