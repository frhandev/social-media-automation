using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SocialFlow.Application.Media;
using SocialFlow.Domain.SocialAccounts;
using SocialFlow.Infrastructure.Media;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.YouTube;

public sealed class YouTubeAuthorizationService(
    ApplicationDbContext db,
    IOptions<YouTubeOAuthOptions> options,
    YouTubeCredentialProtector protector,
    TimeProvider clock
)
{
    private readonly YouTubeOAuthOptions _options = options.Value;

    public bool Enabled => _options.Enabled;

    internal static string HashState(string state)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
    }

    internal async Task<(int Status, long Version)> ValidateAccessAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        bool requireOwner,
        CancellationToken cancellationToken
    )
    {
        var access = await MediaWorkspaceAccess.ValidateAsync(
            db,
            clock,
            userId,
            sessionId,
            workspaceId,
            requireOwner,
            cancellationToken
        );

        if (access != MediaUploadStatus.Success)
        {
            var status = access switch
            {
                MediaUploadStatus.InvalidSession => 401,
                MediaUploadStatus.Forbidden => 403,
                MediaUploadStatus.InvalidInput => 400,
                _ => 404,
            };

            return (status, 0);
        }

        if (requireOwner)
        {
            var confirmed = await db
                .Users.AsNoTracking()
                .AnyAsync(user => user.Id == userId && user.EmailConfirmed, cancellationToken);

            if (!confirmed)
            {
                return (403, 0);
            }
        }

        var version = await db
            .WorkspaceContexts.AsNoTracking()
            .Where(context =>
                context.UserId == userId
                && context.SessionId == sessionId
                && context.WorkspaceId == workspaceId
            )
            .Select(context => context.ContextVersion)
            .SingleAsync(cancellationToken);

        return (200, version);
    }

    public async Task<(int Status, string? Url)> StartAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        string returnPath,
        CancellationToken cancellationToken
    )
    {
        if (!_options.Enabled)
        {
            return (503, null);
        }

        if (!string.Equals(returnPath, YouTubeOAuthOptions.ReturnPath, StringComparison.Ordinal))
        {
            return (400, null);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(
            userId,
            sessionId,
            workspaceId,
            true,
            cancellationToken
        );

        if (access.Status != 200)
        {
            return (access.Status, null);
        }

        var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(64));

        var challenge = WebEncoders.Base64UrlEncode(
            SHA256.HashData(Encoding.ASCII.GetBytes(verifier))
        );

        var now = clock.GetUtcNow().UtcDateTime;

        var stateId = Guid.NewGuid();

        db.OAuthStates.Add(
            new OAuthState
            {
                Id = stateId,
                WorkspaceId = workspaceId,
                UserId = userId,
                SessionId = sessionId,
                Provider = "youtube",
                StateHash = HashState(state),
                ProtectedCodeVerifier = protector.ProtectVerifier(
                    workspaceId,
                    stateId,
                    access.Version,
                    verifier
                ),
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddMinutes(10),
            }
        );

        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        var parameters = new Dictionary<string, string?>
        {
            ["client_id"] = _options.ClientId,
            ["redirect_uri"] = _options.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = string.Join(" ", YouTubeOAuthOptions.RequiredScopes),
            ["access_type"] = "offline",
            ["prompt"] = "consent",
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
        };

        var url = QueryHelpers.AddQueryString(
            "https://accounts.google.com/o/oauth2/v2/auth",
            parameters
        );

        return (200, url);
    }
}
