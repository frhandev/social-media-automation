using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SocialFlow.Application.Email;
using SocialFlow.Tests.TestEndpoints;

namespace SocialFlow.Tests.Infrastructure;

public sealed class SocialFlowApiFactory(
    string connectionString,
    string environment = "Development")
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(
        IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);

        builder.ConfigureAppConfiguration(
            (_, configuration) =>
            {
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"]
                            = connectionString
                    });
            });

        builder.ConfigureTestServices(services =>
        {
            services.AddControllers()
                .AddApplicationPart(
                    typeof(TestExceptionController)
                        .Assembly);

            services.RemoveAll<IEmailService>();

            services.AddSingleton<IEmailService>(
                new DiscardEmailService());
        });
    }

    private sealed class DiscardEmailService
        : IEmailService
    {
        public Task SendAsync(
            string to,
            string subject,
            string body,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.CompletedTask;
        }
    }
}