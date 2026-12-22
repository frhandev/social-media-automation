using SocialFlow.Application.Media.DTOs;

namespace SocialFlow.Application.Media;

public interface IMediaUploadService
{
    Task<MediaUploadResult> UploadAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        string fileName,
        string? contentType,
        Stream content,
        CancellationToken cancellationToken = default
    );
}

public enum MediaUploadStatus
{
    Success,
    InvalidInput,
    InvalidSession,
    WorkspaceUnavailable,
    Forbidden,
    FileTooLarge,
    UnsupportedMediaType,
}

public sealed record MediaUploadResult(MediaUploadStatus Status, MediaResponse? Media = null);
