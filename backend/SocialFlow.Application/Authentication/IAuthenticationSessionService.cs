namespace SocialFlow.Application.Authentication;

public interface IAuthenticationSessionService
{
    Task<Guid> CreateAsync(
        Guid userId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);
}