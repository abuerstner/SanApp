using SanApp.Domain.Common;

namespace SanApp.Domain.Tests.Common;

public sealed class ImageUploadTests
{
    [Theory]
    [InlineData("image/jpeg", new byte[] { 0xff, 0xd8, 0xff })]
    [InlineData("image/png", new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a })]
    [InlineData("image/webp", new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 })]
    public void Supported_image_signatures_are_accepted(string contentType, byte[] data) =>
        Assert.True(ImageUpload.IsValid(data, contentType));

    [Fact]
    public void Unsupported_content_types_mismatched_signatures_and_oversized_images_are_rejected()
    {
        Assert.False(ImageUpload.IsValid([0xff, 0xd8, 0xff], "image/svg+xml"));
        Assert.False(ImageUpload.IsValid([0, 0, 0], "image/jpeg"));

        var oversizedImage = new byte[ImageUpload.MaximumSizeInBytes + 1];
        Assert.False(ImageUpload.IsValid(oversizedImage, "image/jpeg"));
        Assert.True(ImageUpload.IsOptionalValid(null, null));
        Assert.False(ImageUpload.IsOptionalValid(null, "image/jpeg"));
    }
}