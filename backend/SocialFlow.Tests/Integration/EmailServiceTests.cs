using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SocialFlow.Application.Email;
using SocialFlow.Infrastructure.Email;

namespace SocialFlow.Tests.Integration;

public sealed class EmailServiceTests
{
    private const string Sender =
        "no-reply@socialflow.test";

    private const string Recipient =
        "alex@example.com";

    private const string Subject =
        "SocialFlow AI - Test Email";

    private const string Body =
        "Email service integration test.";

    private static SmtpEmailService CreateSender(
        string host = "127.0.0.1",
        int port = 1025,
        bool enabled = true)
    {
        return new SmtpEmailService(
            Options.Create(
                new EmailOptions
                {
                    Enabled = enabled,
                    Host = host,
                    Port = port,
                    FromName = "SocialFlow AI",
                    FromAddress = Sender,
                    TimeoutSeconds = 5
                }));
    }

    private static ServiceProvider CreateProvider(
        bool enabled,
        bool isDevelopment,
        int port = 1025)
    {
        var configuration =
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Email:Enabled"] =
                            enabled.ToString(),

                        ["Email:Host"] =
                            "127.0.0.1",

                        ["Email:Port"] =
                            port.ToString(),

                        ["Email:FromName"] =
                            "SocialFlow AI",

                        ["Email:FromAddress"] =
                            Sender
                    })
                .Build();

        var services = new ServiceCollection();

        services.AddSocialFlowEmail(
            configuration,
            isDevelopment);

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Email_SendAsync_DeliversMessageToMailpit()
    {
        await using var mailpit =
            new ContainerBuilder(
                "axllent/mailpit:v1.34.1")

                .WithPortBinding(1025, true)

                .WithPortBinding(8025, true)

                .WithWaitStrategy(
                    Wait.ForUnixContainer()
                        .UntilExternalTcpPortIsAvailable(1025)
                        .UntilExternalTcpPortIsAvailable(8025)
                        .UntilContainerIsHealthy())

                .Build();

        await mailpit.StartAsync();

        var sender = CreateSender(
            host: mailpit.Hostname,
            port: mailpit.GetMappedPublicPort(1025));

        await sender.SendAsync(
            Recipient,
            Subject,
            Body);

        using var client = new HttpClient
        {
            BaseAddress = new UriBuilder(
                "http",
                mailpit.Hostname,
                mailpit.GetMappedPublicPort(8025))
                .Uri,

            Timeout = TimeSpan.FromSeconds(10)
        };

        JsonElement message = default;

        for (var attempt = 0; attempt < 20; attempt++)
        {
            using var response =
                await client.GetAsync(
                    "/api/v1/message/latest");

            if (response.IsSuccessStatusCode)
            {
                message = await response.Content
                    .ReadFromJsonAsync<JsonElement>();

                break;
            }

            Assert.Equal(
                HttpStatusCode.NotFound,
                response.StatusCode);

            await Task.Delay(250);
        }

        Assert.Equal(
            JsonValueKind.Object,
            message.ValueKind);

        Assert.Equal(
            Subject,
            message.GetProperty("Subject").GetString());

        Assert.Equal(
            Sender,
            message
                .GetProperty("From")
                .GetProperty("Address")
                .GetString());

        var recipient = Assert.Single(
            message.GetProperty("To").EnumerateArray());

        Assert.Equal(
            Recipient,
            recipient.GetProperty("Address").GetString());

        Assert.Equal(
            Body,
            message.GetProperty("Text")
                .GetString()?
                .TrimEnd('\r', '\n'));
    }

    [Fact]
    public async Task Email_Disabled_ThrowsDeliveryException()
    {
        using var provider = CreateProvider(
            enabled: false,
            isDevelopment: false);

        using var scope = provider.CreateScope();

        var sender = scope.ServiceProvider
            .GetRequiredService<IEmailService>();

        await Assert.ThrowsAsync<EmailDeliveryException>(
            () => sender.SendAsync(
                Recipient,
                Subject,
                Body));
    }

    [Fact]
    public async Task Email_CancelledOperation_ThrowsCancellation()
    {
        var sender = CreateSender();

        using var cancellationSource =
            new CancellationTokenSource();

        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sender.SendAsync(
                Recipient,
                Subject,
                Body,
                cancellationSource.Token));
    }

    [Fact]
    public void Email_EnabledInProduction_RejectsConfiguration()
    {
        using var provider = CreateProvider(
            enabled: true,
            isDevelopment: false);

        var options = provider
            .GetRequiredService<IOptions<EmailOptions>>();

        var exception = Assert.Throws<OptionsValidationException>(
            () => _ = options.Value);

        Assert.Contains(
            "Local email delivery is development-only.",
            exception.Failures);
    }

    [Fact]
    public void Email_InvalidPort_RejectsConfiguration()
    {
        using var provider = CreateProvider(
            enabled: true,
            isDevelopment: true,
            port: 0);

        var options = provider
            .GetRequiredService<IOptions<EmailOptions>>();

        Assert.Throws<OptionsValidationException>(
            () => _ = options.Value);
    }

    [Fact]
    public async Task Email_SmtpFailure_ThrowsDeliveryException()
    {
        var listener = new TcpListener(
            IPAddress.Loopback,
            0);

        listener.Start();

        try
        {
            var port = ((IPEndPoint)
                listener.LocalEndpoint).Port;

            var sender = CreateSender(port: port);

            using var cancellationSource =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(10));

            var serverTask = Task.Run(
                async () =>
                {
                    using var connection =
                        await listener.AcceptTcpClientAsync(
                            cancellationSource.Token);

                    // Close without a valid SMTP greeting.
                });

            await Assert.ThrowsAsync<EmailDeliveryException>(
                () => sender.SendAsync(
                    Recipient,
                    Subject,
                    Body,
                    cancellationSource.Token));

            await serverTask;
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Email_CancelledDuringSmtp_ThrowsCancellation()
    {
        var listener = new TcpListener(
            IPAddress.Loopback, 0);

        listener.Start();

        try
        {
            var port = ((IPEndPoint)
                listener.LocalEndpoint).Port;

            var sender = CreateSender(port: port);

            using var cancellationSource =
                new CancellationTokenSource();

            using var guard =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(10));

            var sendTask = sender.SendAsync(
                Recipient,
                Subject,
                Body,
                cancellationSource.Token);

            using var connection =
                await listener.AcceptTcpClientAsync(
                    guard.Token);

            cancellationSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                async () => await sendTask.WaitAsync(
                    TimeSpan.FromSeconds(3)));
        }
        finally
        {
            listener.Stop();
        }
    }
}