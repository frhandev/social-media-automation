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

        return services;
    }
}
