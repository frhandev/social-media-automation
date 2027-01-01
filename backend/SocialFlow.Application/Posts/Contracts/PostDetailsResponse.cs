namespace SocialFlow.Application.Posts.Contracts;

public sealed record PostDetailsResponse(
    Guid Id,
    Guid WorkspaceId,
    Guid CreatedByUserId,
    string Title,
    string? Description,
    Guid? MediaAssetId,
    string WorkflowStatus,
    IReadOnlyList<PostPlatformContentResponse> PlatformContents,
    long Version,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc
);
