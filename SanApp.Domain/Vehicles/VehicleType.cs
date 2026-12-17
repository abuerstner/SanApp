using SanApp.Domain.Common;

namespace SanApp.Domain.Vehicles;

public sealed class VehicleType : AggregateRoot
{
    private VehicleType()
    {
    }

    private VehicleType(VehicleTypeId id, string name, string? imagePath)
    {
        Id = id;
        Name = name.Trim();
        NormalizedName = Name.ToUpperInvariant();
        ImagePath = imagePath;
        IsActive = true;
    }

    public VehicleTypeId Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string? ImagePath { get; private set; }

    public byte[]? ImageData { get; private set; }

    public string? ImageContentType { get; private set; }

    public bool IsActive { get; private set; }

    public static bool TryCreate(
        VehicleTypeId id,
        string? name,
        out VehicleType? vehicleType,
        string? imagePath = null)
    {
        vehicleType = null;
        if (id.Value == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return false;
        }

        vehicleType = new VehicleType(id, name, imagePath);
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

    public static IReadOnlyCollection<VehicleType> CreateDefaultTypes() =>
    [
        new VehicleType(new VehicleTypeId(Guid.Parse("21d2f2c6-53d7-4e16-9b20-000000000001")), "RTW", "/pictures/RTW.jpeg"),
        new VehicleType(new VehicleTypeId(Guid.Parse("21d2f2c6-53d7-4e16-9b20-000000000002")), "KTW", "/pictures/KTW.jpeg"),
        new VehicleType(new VehicleTypeId(Guid.Parse("21d2f2c6-53d7-4e16-9b20-000000000003")), "NotfallKTW", "/pictures/NotfallRTW.jpeg"),
        new VehicleType(new VehicleTypeId(Guid.Parse("21d2f2c6-53d7-4e16-9b20-000000000004")), "NEF", "/pictures/NEF.jpeg"),
        new VehicleType(new VehicleTypeId(Guid.Parse("21d2f2c6-53d7-4e16-9b20-000000000005")), "Mannschaftstransportwagen", "/pictures/MTW.jpeg")
    ];
}