using SocialFlow.Domain.Media;

namespace SocialFlow.Application.Media.DTOs;

public sealed record MediaResponse(
    Guid Id,
    Guid WorkspaceId,
    string OriginalFileName,
    string MediaType,
    string MimeType,
    long SizeBytes,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc
)
{
    public static MediaResponse FromAsset(MediaAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var mediaType = asset.MediaType switch
        {
            Domain.Media.MediaType.Image => "image",
            Domain.Media.MediaType.Video => "video",
            _ => throw new InvalidOperationException("Unsupported media type."),
        };

        return new MediaResponse(
            asset.Id,
            asset.WorkspaceId,
            asset.OriginalFileName,
            mediaType,
            asset.MimeType,
            asset.SizeBytes,
            asset.CreatedAtUtc,
            asset.UpdatedAtUtc
        );
    }
}
