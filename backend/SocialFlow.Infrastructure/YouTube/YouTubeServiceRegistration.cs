using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace SocialFlow.Infrastructure.YouTube;

public static class YouTubeServiceRegistration
{
    public static IServiceCollection AddYouTubeIntegration(this IServiceCollection services)
    {
        var dataProtection = services.AddDataProtection();

        if (OperatingSystem.IsWindows())
        {
            var localApplicationData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData
            );

            if (string.IsNullOrWhiteSpace(localApplicationData))
            {
                throw new InvalidOperationException(
                    "A Windows user profile is required for Data Protection."
                );
            }

            var directory = new DirectoryInfo(
                Path.Combine(localApplicationData, "ASP.NET", "DataProtection-Keys")
            );

            dataProtection.PersistKeysToFileSystem(directory).ProtectKeysWithDpapi();
        }

        services.AddSingleton<YouTubeCredentialProtector>();

        services.AddScoped<YouTubeAuthorizationService>();

        services.AddScoped<YouTubeCallbackService>();

        services.AddScoped<YouTubeAccountQueryService>();

        services.AddScoped<YouTubeTokenService>();

        services.AddHostedService<YouTubeTokenRefreshWorker>();

        services
            .AddHttpClient<GoogleYouTubeClient>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(20);

                client.MaxResponseContentBufferSize = 1024 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
                new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }
            )
            .RemoveAllLoggers();

        services
            .AddHttpClient(YouTubeTokenService.HttpClientName, client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);

                client.MaxResponseContentBufferSize = 64 * 1024;
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
                new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }
            )
            .RemoveAllLoggers();

        return services;
    }
}
