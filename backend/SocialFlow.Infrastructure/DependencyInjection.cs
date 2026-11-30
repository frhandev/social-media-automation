
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using SocialFlow.Infrastructure.Configuration;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(
                DatabaseOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(
                    options.DefaultConnection),
                "DefaultConnection is required.")
            .ValidateOnStart();

        services.AddDbContext<ApplicationDbContext>((ServiceProvider, options) =>
        {
            var databaseOptions = ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;

            options.UseNpgsql(databaseOptions.DefaultConnection);
        });


        services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>(
                name: "postgresql",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"]);

        return services;
    }
}