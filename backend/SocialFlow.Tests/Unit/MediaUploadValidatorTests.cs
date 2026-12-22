using SocialFlow.Application.Media;
using SocialFlow.Domain.Media;

namespace SocialFlow.Tests.Unit;

public sealed class MediaUploadValidatorTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a3ioAAAAASUVORK5CYII="
    );

    [Fact]
    public async Task ValidPng_IsAcceptedAndStreamIsRewound()
    {
        using var stream = new MemoryStream(Png);

        var result = await MediaUploadValidator.ValidateAsync("photo.png", "image/png", stream);

        Assert.Equal(MediaUploadStatus.Success, result.Status);
        Assert.Equal(MediaType.Image, result.MediaType);
        Assert.Equal("image/png", result.MimeType);
        Assert.Equal(0L, stream.Position);
    }

    [Fact]
    public async Task ValidJpegSignature_IsAccepted()
    {
        byte[] bytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00];

        using var stream = new MemoryStream(bytes);

        var result = await MediaUploadValidator.ValidateAsync("photo.jpg", "image/jpeg", stream);

        Assert.Equal(MediaUploadStatus.Success, result.Status);
        Assert.Equal(MediaType.Image, result.MediaType);
    }

    [Fact]
    public async Task ValidWebpHeader_IsAccepted()
    {
        byte[] bytes =
        [
            0x52,
            0x49,
            0x46,
            0x46,
            0x08,
            0x00,
            0x00,
            0x00,
            0x57,
            0x45,
            0x42,
            0x50,
            0x56,
            0x50,
            0x38,
            0x20,
        ];

        using var stream = new MemoryStream(bytes);

        var result = await MediaUploadValidator.ValidateAsync("photo.webp", "image/webp", stream);

        Assert.Equal(MediaUploadStatus.Success, result.Status);
    }

    [Fact]
    public async Task ValidMp4Header_IsAccepted()
    {
        byte[] bytes =
        [
            0x00,
            0x00,
            0x00,
            0x10,
            0x66,
            0x74,
            0x79,
            0x70,
            0x69,
            0x73,
            0x6F,
            0x6D,
            0x00,
            0x00,
            0x00,
            0x00,
        ];

        using var stream = new MemoryStream(bytes);

        var result = await MediaUploadValidator.ValidateAsync("video.mp4", "video/mp4", stream);

        Assert.Equal(MediaUploadStatus.Success, result.Status);
        Assert.Equal(MediaType.Video, result.MediaType);
    }

    [Theory]
    [InlineData("photo.exe", "application/octet-stream")]
    [InlineData("photo.svg", "image/svg+xml")]
    [InlineData("photo.png", "text/html")]
    public async Task UnsupportedExtensionOrMime_IsRejected(string fileName, string contentType)
    {
        using var stream = new MemoryStream(Png);

        var result = await MediaUploadValidator.ValidateAsync(fileName, contentType, stream);

        Assert.Equal(MediaUploadStatus.UnsupportedMediaType, result.Status);
    }

    [Fact]
    public async Task FakePngSignature_IsRejected()
    {
        byte[] bytes = [1, 2, 3, 4, 5];

        using var stream = new MemoryStream(bytes);

        var result = await MediaUploadValidator.ValidateAsync("photo.png", "image/png", stream);

        Assert.Equal(MediaUploadStatus.UnsupportedMediaType, result.Status);
    }

    [Theory]
    [InlineData("../photo.png")]
    [InlineData("folder\\photo.png")]
    [InlineData("C:photo.png")]
    [InlineData("photo\0.png")]
    [InlineData("")]
    public async Task UnsafeFilename_IsRejected(string fileName)
    {
        using var stream = new MemoryStream(Png);

        var result = await MediaUploadValidator.ValidateAsync(fileName, "image/png", stream);

        Assert.Equal(MediaUploadStatus.InvalidInput, result.Status);
    }

    [Fact]
    public async Task EmptyFile_IsRejected()
    {
        using var stream = new MemoryStream();

        var result = await MediaUploadValidator.ValidateAsync("photo.png", "image/png", stream);

        Assert.Equal(MediaUploadStatus.InvalidInput, result.Status);
    }

    [Fact]
    public async Task ImageOverTenMiB_IsRejected()
    {
        using var stream = new MemoryStream();

        stream.SetLength(MediaUploadValidator.MaxImageBytes + 1);

        var result = await MediaUploadValidator.ValidateAsync("photo.png", "image/png", stream);

        Assert.Equal(MediaUploadStatus.FileTooLarge, result.Status);
    }

    [Fact]
    public async Task OctetStream_WithValidSignature_IsAccepted()
    {
        using var stream = new MemoryStream(Png);

        var result = await MediaUploadValidator.ValidateAsync(
            "photo.png",
            "application/octet-stream",
            stream
        );

        Assert.Equal(MediaUploadStatus.Success, result.Status);
        Assert.Equal("image/png", result.MimeType);
    }
}
