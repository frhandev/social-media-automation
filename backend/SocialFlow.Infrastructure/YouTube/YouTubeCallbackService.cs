using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.YouTube;

public sealed partial class YouTubeCallbackService(
    ApplicationDbContext db,
    YouTubeAuthorizationService authorization,
    YouTubeCredentialProtector protector,
    GoogleYouTubeClient google,
    TimeProvider clock
)
{
    private sealed class ConsumedAuthorization
    {
        public required Guid WorkspaceId { get; init; }

        public required long ContextVersion { get; init; }

        public required string Verifier { get; init; }
    }

    private async Task<ConsumedAuthorization?> ConsumeAsync(
        Guid userId,
        Guid sessionId,
        string state,
        CancellationToken cancellationToken
    )
    {
        if (
            !authorization.Enabled
            || state.Length != 43
            || !state.All(character =>
                char.IsAsciiLetterOrDigit(character) || character == '-' || character == '_'
            )
        )
        {
            return null;
        }

        var hash = YouTubeAuthorizationService.HashState(state);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var stored = await db
            .OAuthStates.AsNoTracking()
            .SingleOrDefaultAsync(
                item =>
                    item.StateHash == hash
                    && item.Provider == "youtube"
                    && item.UserId == userId
                    && item.SessionId == sessionId,
                cancellationToken
            );

        if (
            stored is null
            || stored.ConsumedAtUtc is not null
            || stored.ProtectedCodeVerifier is null
            || stored.ExpiresAtUtc <= clock.GetUtcNow().UtcDateTime
        )
        {
            return null;
        }

        var access = await authorization.ValidateAccessAsync(
            userId,
            sessionId,
            stored.WorkspaceId,
            true,
            cancellationToken
        );

        if (access.Status != 200)
        {
            return null;
        }

        string verifier;

        try
        {
            verifier = protector.UnprotectVerifier(
                stored.WorkspaceId,
                stored.Id,
                access.Version,
                stored.ProtectedCodeVerifier
            );
        }
        catch (CryptographicException)
        {
            return null;
        }

        var now = clock.GetUtcNow().UtcDateTime;

        var affected = await db
            .OAuthStates.Where(item =>
                item.Id == stored.Id
                && item.StateHash == hash
                && item.SessionId == sessionId
                && item.UserId == userId
                && item.WorkspaceId == stored.WorkspaceId
                && item.Provider == "youtube"
                && item.ConsumedAtUtc == null
                && item.CreatedAtUtc <= now
                && item.ExpiresAtUtc > now
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(item => item.ConsumedAtUtc, (DateTime?)now)
                        .SetProperty(item => item.ProtectedCodeVerifier, (string?)null),
                cancellationToken
            );

        if (affected != 1)
        {
            return null;
        }

        await transaction.CommitAsync(cancellationToken);

        return new ConsumedAuthorization
        {
            WorkspaceId = stored.WorkspaceId,
            ContextVersion = access.Version,
            Verifier = verifier,
        };
    }

    private Task<GoogleYouTubeClient.TokenResult?> ExchangeAsync(
        string code,
        string verifier,
        CancellationToken cancellationToken
    )
    {
        return google.ExchangeAsync(code, verifier, cancellationToken);
    }
}
