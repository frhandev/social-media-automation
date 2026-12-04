using SocialFlow.Application.Authentication;
using SocialFlow.Application.Email;

namespace SocialFlow.API.Authentication;

public sealed class EmailConfirmationWorker(
    EmailConfirmationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<EmailConfirmationWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        try
        {
            await foreach (
                var email in queue.ReadAllAsync(
                    stoppingToken))
            {
                try
                {
                    using var scope =
                        scopeFactory.CreateScope();

                    var confirmationService =
                        scope.ServiceProvider
                            .GetRequiredService<
                                IEmailConfirmationService>();

                    await confirmationService
                        .SendConfirmationLinkAsync(
                            email,
                            stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (EmailDeliveryException)
                {
                    logger.LogWarning(
                        "Email confirmation delivery failed.");
                }
                catch (Exception)
                {
                    logger.LogError(
                        "Email confirmation processing failed.");
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal application shutdown.
        }
    }
}