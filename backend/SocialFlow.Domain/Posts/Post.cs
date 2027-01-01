using SocialFlow.Domain.Media;
using SocialFlow.Domain.Workspaces;

namespace SocialFlow.Domain.Posts;

public sealed class Post
{
    public Guid Id { get; set; }

    public Guid WorkspaceId { get; set; }

    public Guid CreatedByUserId { get; set; }

    public Guid? MediaAssetId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public PostWorkflowStatus WorkflowStatus { get; set; } = PostWorkflowStatus.Draft;

    public long Version { get; set; } = 1;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public Workspace Workspace { get; set; } = null!;

    public MediaAsset? MediaAsset { get; set; }

    public ICollection<PostPlatformContent> PlatformContents { get; set; } =
        new List<PostPlatformContent>();
}
