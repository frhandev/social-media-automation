using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Media.DTOs;

namespace SocialFlow.Application.Media;

public interface IMediaResourceService
{
    Task<MediaResourceResult<PagedResponse<MediaResponse>>> ListAsync(
        MediaRequestContext context,
        MediaListRequest request,
        CancellationToken cancellationToken = default
    );

    Task<MediaResourceResult<MediaResponse>> GetAsync(
        MediaRequestContext context,
        Guid mediaId,
        CancellationToken cancellationToken = default
    );

    Task<MediaResourceResult<MediaContent>> OpenContentAsync(
        MediaRequestContext context,
        Guid mediaId,
        CancellationToken cancellationToken = default
    );

    Task<MediaResourceStatus> DeleteAsync(
        MediaRequestContext context,
        Guid mediaId,
        CancellationToken cancellationToken = default
    );
}

public readonly record struct MediaRequestContext(Guid UserId, Guid SessionId, Guid WorkspaceId);

public enum MediaResourceStatus
{
    Success,
    InvalidInput,
    InvalidSession,
    WorkspaceUnavailable,
    Forbidden,
    NotFound,
    InUse,
}

public sealed record MediaResourceResult<T>(MediaResourceStatus Status, T? Value = null)
    where T : class;

public sealed record MediaContent(Stream Content, string MimeType);
