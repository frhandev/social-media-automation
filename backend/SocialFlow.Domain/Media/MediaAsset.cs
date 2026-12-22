
using SocialFlow.Domain.Workspaces;

namespace SocialFlow.Domain.Media;

public sealed class MediaAsset
{
    public Guid Id { get; set; }

    public Guid WorkspaceId { get; set; }

    public Guid CreatedByUserId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;

    public MediaType MediaType { get; set; }

    public string MimeType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public Workspace Workspace { get; set; } = null!;

    public const long MaxSizeBytes = 100L * 1024 * 1024;

    public static string CreateStorageKey(
        Guid workspaceId,
        Guid mediaId)
    {
        if (workspaceId == Guid.Empty)
        {
            throw new ArgumentException(
                "Workspace ID is required.",
                nameof(workspaceId));
        }

        if (mediaId == Guid.Empty)
        {
            throw new ArgumentException(
                "Media ID is required.",
                nameof(mediaId));
        }

        return $"{workspaceId:N}/{mediaId:N}";
    }
}
