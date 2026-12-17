namespace SanApp.Domain.Common;

public static class ImageUpload
{
    public const int MaximumSizeInBytes = 2 * 1024 * 1024;

    public static bool IsOptionalValid(byte[]? data, string? contentType) =>
        data is null && contentType is null || IsValid(data, contentType);

    public static bool IsValid(byte[]? data, string? contentType)
    {
        if (data is null || data.Length == 0 || data.Length > MaximumSizeInBytes || string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        return contentType.ToLowerInvariant() switch
        {
            "image/jpeg" => data.Length >= 3 && data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff,
            "image/png" => data.Length >= 8
                && data[0] == 0x89
                && data[1] == 0x50
                && data[2] == 0x4e
                && data[3] == 0x47
                && data[4] == 0x0d
                && data[5] == 0x0a
                && data[6] == 0x1a
                && data[7] == 0x0a,
            "image/webp" => data.Length >= 12
                && data[0] == (byte)'R'
                && data[1] == (byte)'I'
                && data[2] == (byte)'F'
                && data[3] == (byte)'F'
                && data[8] == (byte)'W'
                && data[9] == (byte)'E'
                && data[10] == (byte)'B'
                && data[11] == (byte)'P',
            _ => false
        };
    }
}