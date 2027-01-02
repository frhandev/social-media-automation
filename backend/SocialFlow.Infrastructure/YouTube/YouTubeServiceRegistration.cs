using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace SocialFlow.Infrastructure.YouTube;

public static class YouTubeServiceRegistration
{
    public static IServiceCollection AddYouTubeIntegration(this IServiceCollection services)
    {
        services.AddDataProtection();

        services.AddSingleton<YouTubeCredentialProtector>();

        services.AddScoped<YouTubeAuthorizationService>();

        services.AddScoped<YouTubeCallbackService>();

        services.AddScoped<YouTubeAccountQueryService>();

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

        return services;
    }
}
