using SocialFlow.Application.Posts.Contracts;

namespace SocialFlow.Application.Posts;

public interface IPostCommandService
{
    Task<PostCommandResult<PostDetailsResponse>> CreateAsync(
        PostRequestContext context,
        CreatePostRequest request,
        CancellationToken cancellationToken = default
    );
}

public enum PostCommandStatus
{
    Success,
    InvalidInput,
    InvalidSession,
    WorkspaceUnavailable,
    Forbidden,
    NotFound,
}

public sealed record PostCommandResult<T>(
    PostCommandStatus Status,
    T? Value = null,
    string? Error = null
)
    where T : class;
