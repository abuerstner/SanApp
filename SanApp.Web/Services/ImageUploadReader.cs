using Microsoft.AspNetCore.Components.Forms;
using SanApp.Domain.Common;

namespace SanApp.Web.Services;

public static class ImageUploadReader
{
    public static async Task<(byte[] Data, string ContentType)> ReadAsync(
        IBrowserFile file,
        CancellationToken cancellationToken = default)
    {
        if (file.Size is <= 0 or > ImageUpload.MaximumSizeInBytes)
        {
            throw new InvalidDataException("Das Bild darf höchstens 2 MB groß sein.");
        }

        await using var source = file.OpenReadStream(ImageUpload.MaximumSizeInBytes, cancellationToken);
        using var buffer = new MemoryStream((int)file.Size);
        await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        var data = buffer.ToArray();
        if (!ImageUpload.IsValid(data, file.ContentType))
        {
            throw new InvalidDataException("Wählen Sie ein gültiges JPEG-, PNG- oder WebP-Bild aus.");
        }

        return (data, file.ContentType);
    }
}