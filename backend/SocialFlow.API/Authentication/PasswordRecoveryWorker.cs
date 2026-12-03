using SocialFlow.Application.Authentication;

namespace SocialFlow.API.Authentication;

public sealed class PasswordRecoveryWorker(PasswordRecoveryQueue queue, IServiceScopeFactory scopeFactory, ILogger<PasswordRecoveryWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var email in queue.ReadAllAsync(stoppingToken))
        {

            try
            {
                using var scope = scopeFactory.CreateScope();

                var recoveryService = scope.ServiceProvider.GetRequiredService<IPasswordRecoveryService>();

                await recoveryService.SendResetLinkAsync(email, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                logger.LogWarning("Password recovery email delivery failed.");
            }
            catch (Exception)
            {
                logger.LogError("Password recovery request processing failed.");
            }
        }
    }
}