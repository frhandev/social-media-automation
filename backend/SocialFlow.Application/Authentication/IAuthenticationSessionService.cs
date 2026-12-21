namespace SocialFlow.Application.Authentication;

public interface IAuthenticationSessionService
{
    Task<Guid> CreateAsync(
        Guid userId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<bool> RenewAsync(
        Guid userId,
        Guid sessionId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);
}