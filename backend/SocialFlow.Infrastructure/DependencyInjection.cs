using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using SocialFlow.Application.Authentication;
using SocialFlow.Application.Media;
using SocialFlow.Application.Posts;
using SocialFlow.Application.Workspaces;
using SocialFlow.Infrastructure.Configuration;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Media;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.Posts;
using SocialFlow.Infrastructure.Workspaces;
using SocialFlow.Infrastructure.YouTube;

namespace SocialFlow.Infrastructure.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment
    )
    {
        services
            .AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.DefaultConnection),
                "DefaultConnection is required."
            )
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<YouTubeOAuthOptions>>(
            new YouTubeOAuthOptionsValidator(isDevelopment)
        );

        services
            .AddOptions<YouTubeOAuthOptions>()
            .Bind(configuration.GetSection(YouTubeOAuthOptions.SectionName))
            .ValidateOnStart();

        services.AddDbContext<ApplicationDbContext>(
            (serviceProvider, options) =>
            {
                var databaseOptions = serviceProvider
                    .GetRequiredService<IOptions<DatabaseOptions>>()
                    .Value;

                options.UseNpgsql(databaseOptions.DefaultConnection);
            }
        );

        services.AddSocialFlowIdentity(isDevelopment);

        services.AddScoped<IAuthenticationService, AuthenticationService>();

        services.AddScoped<WorkspaceService>();

        services.AddScoped<IWorkspaceService>(serviceProvider =>
            serviceProvider.GetRequiredService<WorkspaceService>()
        );

        services.AddScoped<IWorkspaceMembershipValidator>(serviceProvider =>
            serviceProvider.GetRequiredService<WorkspaceService>()
        );

        services.AddSingleton<TimeProvider>(TimeProvider.System);

        services.AddScoped<IAuthenticationSessionService, AuthenticationSessionService>();

        services.AddScoped<IWorkspaceContextService, WorkspaceContextService>();

        services.AddScoped<IWorkspaceSettingsService, WorkspaceSettingsService>();

        services.AddSingleton<IMediaStorage>(_ =>
        {
            var configuredPath = configuration["MediaStorage:RootPath"];

            var rootPath = configuredPath
                ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SocialFlowAI",
                    "media"
                );

            return new LocalMediaStorage(rootPath);
        });

        services.AddScoped<IMediaUploadService, MediaUploadService>();

        services.AddScoped<IMediaResourceService, MediaResourceService>();

        services.AddScoped<IPostQueryService, PostQueryService>();

        services.AddScoped<IPostCommandService, PostCommandService>();

        services
            .AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>(
                name: "postgresql",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"]
            );

        return services;
    }
}
