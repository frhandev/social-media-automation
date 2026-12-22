using System.Buffers.Binary;
using SocialFlow.Domain.Media;

namespace SocialFlow.Application.Media;

public sealed record MediaValidationResult(
    MediaUploadStatus Status,
    MediaType MediaType = default,
    string MimeType = "",
    long MaxBytes = 0
);

public static class MediaUploadValidator
{
    public const long MaxImageBytes = 10L * 1024 * 1024;
    public const long MaxVideoBytes = MediaAsset.MaxSizeBytes;

    public static async Task<MediaValidationResult> ValidateAsync(
        string fileName,
        string? contentType,
        Stream content,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (
            string.IsNullOrWhiteSpace(fileName)
            || fileName.Length > 255
            || fileName.Contains('/')
            || fileName.Contains('\\')
            || fileName.Contains(':')
            || fileName.Any(char.IsControl)
            || !content.CanRead
            || !content.CanSeek
            || content.Length <= 0
        )
        {
            return new(MediaUploadStatus.InvalidInput);
        }

        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        var (mediaType, mimeType, maxBytes) = extension switch
        {
            ".jpg" or ".jpeg" => (MediaType.Image, "image/jpeg", MaxImageBytes),

            ".png" => (MediaType.Image, "image/png", MaxImageBytes),

            ".webp" => (MediaType.Image, "image/webp", MaxImageBytes),

            ".mp4" => (MediaType.Video, "video/mp4", MaxVideoBytes),

            _ => (default(MediaType), "", 0L),
        };

        if (maxBytes == 0)
        {
            return new(MediaUploadStatus.UnsupportedMediaType);
        }

        if (content.Length > maxBytes)
        {
            return new(MediaUploadStatus.FileTooLarge);
        }

        if (
            !string.IsNullOrWhiteSpace(contentType)
            && !string.Equals(
                contentType,
                "application/octet-stream",
                StringComparison.OrdinalIgnoreCase
            )
            && !string.Equals(contentType, mimeType, StringComparison.OrdinalIgnoreCase)
        )
        {
            return new(MediaUploadStatus.UnsupportedMediaType);
        }

        var header = new byte[32];

        content.Position = 0;

        int read;

        try
        {
            read = await content.ReadAtLeastAsync(
                header.AsMemory(),
                header.Length,
                throwOnEndOfStream: false,
                cancellationToken: cancellationToken
            );
        }
        finally
        {
            content.Position = 0;
        }

        if (!HasExpectedSignature(extension, header.AsSpan(0, read), content.Length))
        {
            return new(MediaUploadStatus.UnsupportedMediaType);
        }

        return new MediaValidationResult(MediaUploadStatus.Success, mediaType, mimeType, maxBytes);
    }

    private static bool HasExpectedSignature(
        string extension,
        ReadOnlySpan<byte> header,
        long fileLength
    )
    {
        return extension switch
        {
            ".jpg" or ".jpeg" => header.Length >= 4
                && header[0] == 0xFF
                && header[1] == 0xD8
                && header[2] == 0xFF,

            ".png" => header.Length >= 24
                && header[..8]
                    .SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
                && BinaryPrimitives.ReadUInt32BigEndian(header[8..12]) == 13
                && header[12..16].SequenceEqual("IHDR"u8)
                && BinaryPrimitives.ReadUInt32BigEndian(header[16..20]) > 0
                && BinaryPrimitives.ReadUInt32BigEndian(header[20..24]) > 0,

            ".webp" => header.Length >= 16
                && header[..4].SequenceEqual("RIFF"u8)
                && header[8..12].SequenceEqual("WEBP"u8)
                && (
                    header[12..16].SequenceEqual("VP8 "u8)
                    || header[12..16].SequenceEqual("VP8L"u8)
                    || header[12..16].SequenceEqual("VP8X"u8)
                )
                && (long)BinaryPrimitives.ReadUInt32LittleEndian(header[4..8]) + 8 == fileLength,

            ".mp4" => header.Length >= 16
                && header[4..8].SequenceEqual("ftyp"u8)
                && BinaryPrimitives.ReadUInt32BigEndian(header[..4]) >= 16
                && BinaryPrimitives.ReadUInt32BigEndian(header[..4]) <= fileLength,

            _ => false,
        };
    }
}
