using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.YouTube;

public enum YouTubeTokenStatus
{
    Success,
    Unavailable,
    ReconnectRequired,
    TemporaryFailure,
    ConfigurationError,
    ProtectionError,
}

public sealed class YouTubeTokenResult
{
    public required YouTubeTokenStatus Status { get; init; }

    public string? AccessToken { get; init; }
}

public sealed class YouTubeTokenService(
    ApplicationDbContext db,
    YouTubeCredentialProtector protector,
    IHttpClientFactory httpClientFactory,
    IOptions<YouTubeOAuthOptions> options,
    TimeProvider clock
)
{
    public const string HttpClientName = "YouTubeTokenRefresh";

    public static readonly TimeSpan RefreshWindow = TimeSpan.FromMinutes(5);

    private readonly YouTubeOAuthOptions _options = options.Value;

    public async Task<YouTubeTokenResult> GetAccessTokenAsync(
        Guid workspaceId,
        Guid accountId,
        CancellationToken cancellationToken = default
    )
    {
        if (!_options.Enabled)
        {
            return Failure(YouTubeTokenStatus.ConfigurationError);
        }

        if (workspaceId == Guid.Empty || accountId == Guid.Empty)
        {
            return Failure(YouTubeTokenStatus.Unavailable);
        }

        try
        {
            return await GetOrRefreshAsync(workspaceId, accountId, cancellationToken);
        }
        catch (CryptographicException)
        {
            return Failure(YouTubeTokenStatus.ProtectionError);
        }
        catch (HttpRequestException)
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }
        catch (JsonException)
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }
    }

    private async Task<YouTubeTokenResult> GetOrRefreshAsync(
        Guid workspaceId,
        Guid accountId,
        CancellationToken cancellationToken
    )
    {
        var snapshot = await (
            from tokenCredential in db.TokenCredentials.AsNoTracking()
            join socialAccount in db.SocialAccounts.AsNoTracking()
                on tokenCredential.SocialAccountId equals socialAccount.Id
            join workspace in db.Workspaces.AsNoTracking()
                on socialAccount.WorkspaceId equals workspace.Id
            where
                socialAccount.Id == accountId
                && socialAccount.WorkspaceId == workspaceId
                && tokenCredential.WorkspaceId == workspaceId
                && socialAccount.Provider == "youtube"
                && workspace.DisabledAtUtc == null
            select new
            {
                socialAccount.Status,
                tokenCredential.ProtectedAccessToken,
                tokenCredential.AccessTokenExpiresAtUtc,
            }
        ).SingleOrDefaultAsync(cancellationToken);

        if (snapshot is null)
        {
            return Failure(YouTubeTokenStatus.Unavailable);
        }

        if (snapshot.Status != "connected")
        {
            return Failure(YouTubeTokenStatus.ReconnectRequired);
        }

        var now = clock.GetUtcNow().UtcDateTime;

        if (snapshot.AccessTokenExpiresAtUtc > now.Add(RefreshWindow))
        {
            return Success(
                protector.UnprotectAccessToken(
                    workspaceId,
                    accountId,
                    snapshot.ProtectedAccessToken
                )
            );
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var accounts = await db
            .SocialAccounts.FromSqlInterpolated(
                $"""
                SELECT *, xmin
                FROM "SocialAccounts"
                WHERE "Id" = {accountId}
                  AND "WorkspaceId" = {workspaceId}
                  AND "Provider" = 'youtube'
                FOR UPDATE
                """
            )
            .ToListAsync(cancellationToken);

        var account = accounts.SingleOrDefault();

        if (account is null)
        {
            return Failure(YouTubeTokenStatus.Unavailable);
        }

        if (account.Status != "connected")
        {
            return Failure(YouTubeTokenStatus.ReconnectRequired);
        }

        var workspaceAvailable = await db
            .Workspaces.AsNoTracking()
            .AnyAsync(
                workspace => workspace.Id == workspaceId && workspace.DisabledAtUtc == null,
                cancellationToken
            );

        if (!workspaceAvailable)
        {
            return Failure(YouTubeTokenStatus.Unavailable);
        }

        var credentials = await db
            .TokenCredentials.FromSqlInterpolated(
                $"""
                SELECT *, xmin
                FROM "TokenCredentials"
                WHERE "SocialAccountId" = {accountId}
                  AND "WorkspaceId" = {workspaceId}
                FOR UPDATE
                """
            )
            .ToListAsync(cancellationToken);

        var credential = credentials.SingleOrDefault();

        if (credential is null)
        {
            return Failure(YouTubeTokenStatus.Unavailable);
        }

        now = clock.GetUtcNow().UtcDateTime;

        if (credential.AccessTokenExpiresAtUtc > now.Add(RefreshWindow))
        {
            var existing = protector.UnprotectAccessToken(
                workspaceId,
                accountId,
                credential.ProtectedAccessToken
            );

            await transaction.CommitAsync(cancellationToken);

            return Success(existing);
        }

        var refreshToken = protector.UnprotectRefreshToken(
            workspaceId,
            accountId,
            credential.ProtectedRefreshToken
        );

        var issuedAt = clock.GetUtcNow().UtcDateTime;

        using var client = httpClientFactory.CreateClient(HttpClientName);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://oauth2.googleapis.com/token"
        );

        request.Content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["client_id"] = _options.ClientId,
                ["client_secret"] = _options.ClientSecret,
                ["refresh_token"] = refreshToken,
                ["grant_type"] = "refresh_token",
            }
        );

        using var response = await client.SendAsync(request, cancellationToken);

        if (
            response.StatusCode == HttpStatusCode.TooManyRequests
            || response.StatusCode == HttpStatusCode.RequestTimeout
            || (int)response.StatusCode >= 500
        )
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsByteArrayAsync(cancellationToken)
        );

        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }

        if (!response.IsSuccessStatusCode)
        {
            var error = ReadString(root, "error");

            if (response.StatusCode == HttpStatusCode.BadRequest && error == "invalid_grant")
            {
                account.Status = "expired";

                account.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;

                await db.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                return Failure(YouTubeTokenStatus.ReconnectRequired);
            }

            if (error == "invalid_client")
            {
                return Failure(YouTubeTokenStatus.ConfigurationError);
            }

            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }

        var newAccessToken = ReadString(root, "access_token");

        var tokenType = ReadString(root, "token_type");

        if (
            string.IsNullOrWhiteSpace(newAccessToken)
            || !string.Equals(tokenType, "Bearer", StringComparison.OrdinalIgnoreCase)
            || !root.TryGetProperty("expires_in", out var expiry)
            || expiry.ValueKind != JsonValueKind.Number
            || !expiry.TryGetInt32(out var expiresIn)
            || expiresIn <= 0
            || expiresIn > 86400
        )
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }

        var grantedScope = ReadString(root, "scope");

        if (root.TryGetProperty("scope", out _))
        {
            var scopes = (grantedScope ?? string.Empty).Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );

            if (
                !YouTubeOAuthOptions.RequiredScopes.All(required =>
                    scopes.Contains(required, StringComparer.Ordinal)
                )
            )
            {
                account.Status = "expired";

                account.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;

                await db.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                return Failure(YouTubeTokenStatus.ReconnectRequired);
            }

            account.GrantedScopes = string.Join(
                " ",
                scopes
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(scope => scope, StringComparer.Ordinal)
            );
        }

        var rotatedRefreshToken = ReadString(root, "refresh_token");

        var expiresAt = issuedAt.AddSeconds(expiresIn);

        now = clock.GetUtcNow().UtcDateTime;

        if (expiresAt <= now)
        {
            return Failure(YouTubeTokenStatus.TemporaryFailure);
        }

        credential.ProtectedAccessToken = protector.ProtectAccessToken(
            workspaceId,
            accountId,
            newAccessToken
        );

        if (!string.IsNullOrWhiteSpace(rotatedRefreshToken))
        {
            credential.ProtectedRefreshToken = protector.ProtectRefreshToken(
                workspaceId,
                accountId,
                rotatedRefreshToken
            );
        }

        credential.AccessTokenExpiresAtUtc = expiresAt;

        credential.UpdatedAtUtc = now;

        account.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Success(newAccessToken);
    }

    private static string? ReadString(JsonElement element, string property)
    {
        if (
            !element.TryGetProperty(property, out var value)
            || value.ValueKind != JsonValueKind.String
        )
        {
            return null;
        }

        return value.GetString();
    }

    private static YouTubeTokenResult Success(string token)
    {
        return new YouTubeTokenResult { Status = YouTubeTokenStatus.Success, AccessToken = token };
    }

    private static YouTubeTokenResult Failure(YouTubeTokenStatus status)
    {
        return new YouTubeTokenResult { Status = status };
    }
}
