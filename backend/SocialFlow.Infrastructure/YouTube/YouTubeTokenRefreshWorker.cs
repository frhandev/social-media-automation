using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.YouTube;

public sealed class YouTubeTokenRefreshWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<YouTubeOAuthOptions> options,
    TimeProvider clock,
    ILogger<YouTubeTokenRefreshWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2), clock);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await RefreshDueAccountsAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception)
                {
                    logger.LogWarning("YouTube token maintenance cycle failed.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task RefreshDueAccountsAsync(CancellationToken cancellationToken)
    {
        await using var queryScope = scopeFactory.CreateAsyncScope();

        var db = queryScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var threshold = clock.GetUtcNow().UtcDateTime.Add(YouTubeTokenService.RefreshWindow);

        var accounts = await (
            from credential in db.TokenCredentials.AsNoTracking()
            join account in db.SocialAccounts.AsNoTracking()
                on credential.SocialAccountId equals account.Id
            join workspace in db.Workspaces.AsNoTracking()
                on account.WorkspaceId equals workspace.Id
            where
                account.Provider == "youtube"
                && account.Status == "connected"
                && credential.WorkspaceId == account.WorkspaceId
                && workspace.DisabledAtUtc == null
                && credential.AccessTokenExpiresAtUtc <= threshold
            orderby credential.AccessTokenExpiresAtUtc
            select new { AccountId = account.Id, account.WorkspaceId }
        ).ToListAsync(cancellationToken);

        foreach (var account in accounts)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();

                var service = scope.ServiceProvider.GetRequiredService<YouTubeTokenService>();

                var result = await service.GetAccessTokenAsync(
                    account.WorkspaceId,
                    account.AccountId,
                    cancellationToken
                );

                if (
                    result.Status
                    is YouTubeTokenStatus.ProtectionError
                        or YouTubeTokenStatus.ConfigurationError
                )
                {
                    logger.LogWarning("YouTube token maintenance requires configuration review.");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                logger.LogWarning("YouTube account token maintenance failed.");
            }
        }
    }
}
