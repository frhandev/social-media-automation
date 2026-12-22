namespace SocialFlow.Application.Media;

public interface IMediaStorage
{
    Task<long> SaveAsync(
        Guid workspaceId,
        Guid mediaId,
        Stream content,
        long maxBytes,
        CancellationToken cancellationToken = default
    );

    Task<Stream> OpenReadAsync(
        Guid workspaceId,
        Guid mediaId,
        CancellationToken cancellationToken = default
    );

    Task DeleteAsync(Guid workspaceId, Guid mediaId, CancellationToken cancellationToken = default);
}
