using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Media;
using SocialFlow.Application.SocialAccounts.DTOs;
using SocialFlow.Infrastructure.Media;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.YouTube;

public sealed class YouTubeAccountQueryService(ApplicationDbContext db, TimeProvider clock)
{
    public async Task<(int Status, IReadOnlyList<SocialAccountResponse> Accounts)> ListAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await MediaWorkspaceAccess.ValidateAsync(
            db,
            clock,
            userId,
            sessionId,
            workspaceId,
            false,
            cancellationToken
        );

        if (access != MediaUploadStatus.Success)
        {
            return (
                access == MediaUploadStatus.InvalidSession ? 401 : 404,
                Array.Empty<SocialAccountResponse>()
            );
        }

        var rows = await db
            .SocialAccounts.AsNoTracking()
            .Where(account => account.WorkspaceId == workspaceId && account.Provider == "youtube")
            .OrderBy(account => account.CreatedAtUtc)
            .Select(account => new
            {
                account.Id,
                account.Provider,
                account.DisplayName,
                account.ProviderAccountId,
                account.Status,
                account.GrantedScopes,
                account.LastVerifiedAtUtc,
            })
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        var accounts = rows.Select(account => new SocialAccountResponse(
                account.Id,
                account.Provider,
                account.DisplayName,
                account.ProviderAccountId,
                account.Status,
                account.GrantedScopes.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                account.LastVerifiedAtUtc.HasValue
                    ? new DateTimeOffset(account.LastVerifiedAtUtc.Value)
                    : null
            ))
            .ToArray();

        return (200, accounts);
    }
}
