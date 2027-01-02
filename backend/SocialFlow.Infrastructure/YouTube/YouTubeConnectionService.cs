using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SocialFlow.Domain.SocialAccounts;

namespace SocialFlow.Infrastructure.YouTube;

public sealed partial class YouTubeCallbackService
{
    public async Task<string> CompleteAsync(
        Guid userId,
        Guid sessionId,
        string state,
        string? code,
        string? error,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var consumed = await ConsumeAsync(userId, sessionId, state, cancellationToken);

            if (consumed is null)
            {
                return "invalid_state";
            }

            if (error is not null)
            {
                return error == "access_denied" ? "denied" : "failed";
            }

            if (string.IsNullOrWhiteSpace(code) || code.Length > 4096)
            {
                return "failed";
            }

            var issuedAt = clock.GetUtcNow().UtcDateTime;

            var tokens = await ExchangeAsync(code, consumed.Verifier, cancellationToken);

            if (tokens is null)
            {
                return "authorization_failed";
            }

            var channel = await google.GetChannelAsync(tokens.AccessToken, cancellationToken);

            if (channel is null)
            {
                return "channel_unavailable";
            }

            return await SaveConnectionAsync(
                userId,
                sessionId,
                consumed,
                tokens,
                channel,
                issuedAt,
                cancellationToken
            );
        }
        catch (HttpRequestException)
        {
            return "provider_unavailable";
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return "provider_unavailable";
        }
        catch (JsonException)
        {
            return "provider_unavailable";
        }
        catch (CryptographicException)
        {
            return "failed";
        }
        catch (DbUpdateConcurrencyException)
        {
            return "conflict";
        }
        catch (DbUpdateException)
        {
            return "failed";
        }
    }

    private async Task<string> SaveConnectionAsync(
        Guid userId,
        Guid sessionId,
        ConsumedAuthorization consumed,
        GoogleYouTubeClient.TokenResult tokens,
        GoogleYouTubeClient.ChannelResult channel,
        DateTime issuedAt,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await authorization.ValidateAccessAsync(
            userId,
            sessionId,
            consumed.WorkspaceId,
            true,
            cancellationToken
        );

        if (access.Status != 200 || access.Version != consumed.ContextVersion)
        {
            return "invalid_state";
        }

        var now = clock.GetUtcNow().UtcDateTime;

        var expiresAt = issuedAt.AddSeconds(tokens.ExpiresIn);

        if (expiresAt <= now)
        {
            return "authorization_failed";
        }

        var account = await db.SocialAccounts.SingleOrDefaultAsync(
            item =>
                item.WorkspaceId == consumed.WorkspaceId
                && item.Provider == "youtube"
                && item.ProviderAccountId == channel.Id,
            cancellationToken
        );

        TokenCredential? credential = null;

        if (account is not null)
        {
            credential = await db.TokenCredentials.SingleOrDefaultAsync(
                item =>
                    item.SocialAccountId == account.Id && item.WorkspaceId == consumed.WorkspaceId,
                cancellationToken
            );
        }

        if (string.IsNullOrWhiteSpace(tokens.RefreshToken))
        {
            return "offline_access_required";
        }

        if (account is null)
        {
            account = new SocialAccount
            {
                Id = Guid.NewGuid(),
                WorkspaceId = consumed.WorkspaceId,
                Provider = "youtube",
                ProviderAccountId = channel.Id,
                CreatedAtUtc = now,
            };

            db.SocialAccounts.Add(account);
        }

        account.DisplayName = channel.Title;

        account.Status = "connected";

        account.GrantedScopes = string.Join(
            " ",
            tokens.Scopes.OrderBy(value => value, StringComparer.Ordinal)
        );

        account.LastVerifiedAtUtc = now;

        account.UpdatedAtUtc = now;

        if (credential is null)
        {
            credential = new TokenCredential
            {
                SocialAccountId = account.Id,
                WorkspaceId = account.WorkspaceId,
            };

            db.TokenCredentials.Add(credential);
        }

        credential.ProtectedAccessToken = protector.ProtectAccessToken(
            account.WorkspaceId,
            account.Id,
            tokens.AccessToken
        );

        credential.ProtectedRefreshToken = protector.ProtectRefreshToken(
            account.WorkspaceId,
            account.Id,
            tokens.RefreshToken
        );

        credential.AccessTokenExpiresAtUtc = expiresAt;

        credential.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return "connected";
    }
}
