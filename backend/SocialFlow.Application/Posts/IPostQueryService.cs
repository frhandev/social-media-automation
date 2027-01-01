using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Posts.Contracts;

namespace SocialFlow.Application.Posts;

public interface IPostQueryService
{
    Task<PostQueryResult<PagedResponse<PostListItemResponse>>> ListAsync(
        PostRequestContext context,
        PostListRequest request,
        CancellationToken cancellationToken = default
    );

    Task<PostQueryResult<PostDetailsResponse>> GetAsync(
        PostRequestContext context,
        Guid postId,
        CancellationToken cancellationToken = default
    );
}

public readonly record struct PostRequestContext(Guid UserId, Guid SessionId, Guid WorkspaceId);

public enum PostQueryStatus
{
    Success,
    InvalidInput,
    InvalidSession,
    WorkspaceUnavailable,
    Forbidden,
    NotFound,
}

public sealed record PostQueryResult<T>(PostQueryStatus Status, T? Value = null)
    where T : class;
