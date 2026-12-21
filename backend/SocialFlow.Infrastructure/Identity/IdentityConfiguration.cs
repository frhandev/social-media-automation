using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Identity;

public static class IdentityConfiguration
{
    public static IServiceCollection AddSocialFlowIdentity(
        this IServiceCollection services,
        bool isDevelopment)
    {
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(
            options =>
            {
                // Password policy
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                // User policy
                options.User.RequireUniqueEmail = true;

                // Account lockout
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan =
                    TimeSpan.FromMinutes(15);

                // Unconfirmed users may log in.
                options.SignIn.RequireConfirmedEmail = false;
                options.SignIn.RequireConfirmedAccount = false;

                // Dedicated password reset token provider.
                options.Tokens.PasswordResetTokenProvider =
                    PasswordResetTokenOptions.ProviderName;

                // Email confirmation token provider.
                options.Tokens.EmailConfirmationTokenProvider =
                    EmailConfirmationTokenOptions.ProviderName;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<PasswordResetTokenProvider>(
                PasswordResetTokenOptions.ProviderName)
            .AddTokenProvider<EmailConfirmationTokenProvider>(
                EmailConfirmationTokenOptions.ProviderName);

        services.AddHttpContextAccessor();

        services.AddScoped<SessionCookieEvents>();

        services.Configure<SecurityStampValidatorOptions>(
            options =>
            {
                options.OnRefreshingPrincipal = context =>
                {
                    var sessionClaim = context.CurrentPrincipal?
                        .FindFirst(
                            SessionClaims.SessionIdClaimType);

                    if (sessionClaim is not null &&
                        context.NewPrincipal?.Identity
                            is ClaimsIdentity identity)
                    {
                        foreach (var existing in identity
                            .FindAll(SessionClaims.SessionIdClaimType)
                            .ToArray())
                        {
                            identity.RemoveClaim(existing);
                        }

                        identity.AddClaim(
                            new Claim(
                                SessionClaims.SessionIdClaimType,
                                sessionClaim.Value));
                    }

                    return Task.CompletedTask;
                };
            });


        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = isDevelopment
                ? "socialflow-dev"
                : "__Host-socialflow";

            options.Cookie.HttpOnly = true;

            options.Cookie.SameSite = SameSiteMode.Lax;

            options.Cookie.SecurePolicy = isDevelopment
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

            options.Cookie.Path = "/";
            options.Cookie.Domain = null;

            options.ExpireTimeSpan =
                TimeSpan.FromHours(8);

            options.SlidingExpiration = true;

            options.EventsType = typeof(SessionCookieEvents);
        });

        return services;
    }
}