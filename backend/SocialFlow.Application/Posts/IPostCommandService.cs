using SocialFlow.Application.Posts.Contracts;

namespace SocialFlow.Application.Posts;

public interface IPostCommandService
{
    Task<PostCommandResult<PostDetailsResponse>> CreateAsync(
        PostRequestContext context,
        CreatePostRequest request,
        CancellationToken cancellationToken = default
    );

    Task<PostCommandResult<PostDetailsResponse>> UpdateAsync(
        PostRequestContext context,
        Guid postId,
        UpdatePostRequest request,
        CancellationToken cancellationToken = default
    );

    Task<PostCommandResult<DeletePostResponse>> DeleteAsync(
        PostRequestContext context,
        Guid postId,
        long version,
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
    Conflict,
}

public sealed record PostCommandResult<T>(
    PostCommandStatus Status,
    T? Value = null,
    string? Error = null
)
    where T : class;

public sealed record DeletePostResponse(Guid Id);
