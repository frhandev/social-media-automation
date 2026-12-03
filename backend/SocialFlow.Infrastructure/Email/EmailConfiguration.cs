using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using SocialFlow.Application.Email;

namespace SocialFlow.Infrastructure.Email;

public static class EmailConfiguration
{
    public static IServiceCollection AddSocialFlowEmail(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(
                EmailOptions.SectionName))
            .Validate(
                options => !options.Enabled || isDevelopment,
                "Local email delivery is development-only.")
            .Validate(
                options => !options.Enabled ||
                    options.Host is "127.0.0.1" or "localhost",
                "Only local SMTP hosts are supported.")
            .Validate(
                options => !options.Enabled ||
                    options.Port is >= 1 and <= 65535,
                "Email port is invalid.")
            .Validate(
                options => !options.Enabled ||
                    (
                        !string.IsNullOrWhiteSpace(options.FromName)
                        &&
                        MailboxAddress.TryParse(
                            options.FromAddress,
                            out _)
                    ),
                "Email sender configuration is invalid.")
            .Validate(
                options => !options.Enabled ||
                    options.TimeoutSeconds is >= 1 and <= 60,
                "Email timeout must be between 1 and 60 seconds.")
            .ValidateOnStart();

        services.AddScoped<IEmailService, SmtpEmailService>();

        return services;
    }
}