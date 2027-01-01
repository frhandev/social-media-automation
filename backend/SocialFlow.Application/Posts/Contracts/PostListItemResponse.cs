namespace SocialFlow.Application.Posts.Contracts;

public sealed record PostListItemResponse(
    Guid Id,
    string Title,
    string WorkflowStatus,
    Guid? MediaAssetId,
    IReadOnlyList<string> Platforms,
    long Version,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc
);
