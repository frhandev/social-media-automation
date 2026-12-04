using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SocialFlow.API.Authentication;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Email;
using SocialFlow.Infrastructure.Email;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class EmailConfirmationTests : IAsyncLifetime
{
    private const string Email = "alex@example.com";

    private const string OtherEmail = "other@example.com";

    private const string ConfirmedEmail =
        "confirmed@example.com";

    private const string MissingEmail =
        "missing@example.com";

    private const string Password =
        "ExamplePass123!";

    private const string ConfirmEndpoint =
        "/api/v1/auth/confirm-email";

    private const string ResendEndpoint =
        "/api/v1/auth/resend-confirmation";

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

    private readonly CapturingEmailService mailbox = new();

    private SocialFlowApiFactory factory = null!;

    private WebApplicationFactory<Program> host = null!;

    private Guid userId;

    private Guid otherUserId;

    private Guid confirmedUserId;

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();

        factory = new SocialFlowApiFactory(
            postgres.GetConnectionString());

        host = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailService>();

                services.AddSingleton<IEmailService>(
                    mailbox);
            });
        });

        using var scope = host.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var manager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        userId = await CreateUserAsync(
            manager,
            Email,
            confirmed: false);

        otherUserId = await CreateUserAsync(
            manager,
            OtherEmail,
            confirmed: false);

        confirmedUserId = await CreateUserAsync(
            manager,
            ConfirmedEmail,
            confirmed: true);
    }

    public async Task DisposeAsync()
    {
        host?.Dispose();

        factory?.Dispose();

        await postgres.DisposeAsync();
    }

    // ----------------------------------------
    // Helpers
    // ----------------------------------------

    private static async Task<Guid> CreateUserAsync(
        UserManager<ApplicationUser> manager,
        string email,
        bool confirmed)
    {
        var id = Guid.NewGuid();

        var user = new ApplicationUser
        {
            Id = id,
            UserName = id.ToString("N"),
            FullName = "Confirmation Test User",
            Email = email,
            EmailConfirmed = confirmed
        };

        var result = await manager.CreateAsync(
            user,
            Password);

        Assert.True(result.Succeeded);

        return id;
    }

    private HttpClient CreateClient()
    {
        return host.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                AllowAutoRedirect = false
            });
    }

    private async Task<HttpClient> CreateCsrfClientAsync()
    {
        var client = CreateClient();

        var csrf = await client
            .GetFromJsonAsync<CsrfResponse>(
                "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN",
            csrf.CsrfToken);

        return client;
    }

    private static Task<HttpResponseMessage> ResendAsync(
        HttpClient client,
        string email)
    {
        return client.PostAsJsonAsync(
            ResendEndpoint,
            new ResendConfirmationRequest
            {
                Email = email
            });
    }

    private static Task<HttpResponseMessage> ConfirmAsync(
        HttpClient client,
        Guid id,
        string token)
    {
        return client.PostAsJsonAsync(
            ConfirmEndpoint,
            new ConfirmEmailRequest
            {
                UserID = id,
                ConfirmationToken = token
            });
    }

    private async Task<bool> IsConfirmedAsync(Guid id)
    {
        using var scope = host.Services.CreateScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        var user = await manager.FindByIdAsync(
            id.ToString());

        Assert.NotNull(user);

        return user.EmailConfirmed;
    }

    private async Task<string> GenerateTokenAsync(
        Guid id,
        bool passwordReset = false)
    {
        using var scope = host.Services.CreateScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        var user = await manager.FindByIdAsync(
            id.ToString());

        Assert.NotNull(user);

        var token = passwordReset
            ? await manager
                .GeneratePasswordResetTokenAsync(user)
            : await manager
                .GenerateEmailConfirmationTokenAsync(user);

        return WebEncoders.Base64UrlEncode(
            Encoding.UTF8.GetBytes(token));
    }

    private async Task<string> ReadConfirmationTokenAsync(
        string expectedEmail,
        Guid expectedUserId)
    {
        var message = await mailbox.ReadAsync();

        Assert.Equal(
            expectedEmail,
            message.To);

        Assert.Equal(
            "Confirm your SocialFlow AI email",
            message.Subject);

        var link = Assert.Single(
            message.Body.Split(
                '\n',
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries),
            line => line.StartsWith(
                "http://localhost:3000/confirm-email#",
                StringComparison.Ordinal));

        var uri = new Uri(link);

        Assert.Equal("localhost", uri.Host);

        Assert.Equal(3000, uri.Port);

        Assert.Equal(
            "/confirm-email",
            uri.AbsolutePath);

        Assert.Empty(uri.Query);

        var fragment = QueryHelpers.ParseQuery(
            uri.Fragment.TrimStart('#'));

        Assert.Equal(
            expectedUserId.ToString("D"),
            fragment["userId"].ToString());

        var token =
            fragment["confirmationToken"].ToString();

        Assert.False(
            string.IsNullOrWhiteSpace(token));

        return token;
    }

    // ----------------------------------------
    // Registration + confirmation
    // ----------------------------------------

    [Fact]
    public async Task Register_QueuesConfirmationAndCanConfirm()
    {
        const string registeredEmail =
            "registered@example.com";

        using var client =
            await CreateCsrfClientAsync();

        using var registration =
            await client.PostAsJsonAsync(
                "/api/v1/auth/register",
                new RegisterRequest
                {
                    FullName = "Registered User",
                    Email = registeredEmail,
                    Password = Password
                });

        Assert.Equal(
            HttpStatusCode.Created,
            registration.StatusCode);

        var user =
            await registration.Content
                .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);

        Assert.False(user.EmailConfirmed);

        Assert.False(
            await IsConfirmedAsync(user.Id));

        var token =
            await ReadConfirmationTokenAsync(
                registeredEmail,
                user.Id);

        using var confirmation =
            await ConfirmAsync(
                client,
                user.Id,
                token);

        Assert.Equal(
            HttpStatusCode.NoContent,
            confirmation.StatusCode);

        Assert.Empty(
            await confirmation.Content
                .ReadAsStringAsync());

        Assert.True(
            confirmation.Headers.CacheControl
                ?.NoStore == true);

        Assert.True(
            await IsConfirmedAsync(user.Id));

        using var me =
            await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            me.StatusCode);

        // The account is now eligible for recovery.
        using var recovery =
            await client.PostAsJsonAsync(
                "/api/v1/auth/forgot-password",
                new ForgotPasswordRequest
                {
                    Email = registeredEmail
                });

        Assert.Equal(
            HttpStatusCode.Accepted,
            recovery.StatusCode);

        var resetMessage =
            await mailbox.ReadAsync();

        Assert.Equal(
            registeredEmail,
            resetMessage.To);

        Assert.Equal(
            "Reset your SocialFlow AI password",
            resetMessage.Subject);
    }

    [Fact]
    public async Task Register_DisabledEmail_StillCreatesUser()
    {
        host.Services
            .GetRequiredService<IOptions<EmailOptions>>()
            .Value.Enabled = false;

        using var client =
            await CreateCsrfClientAsync();

        using var response =
            await client.PostAsJsonAsync(
                "/api/v1/auth/register",
                new RegisterRequest
                {
                    FullName = "Offline Mail User",
                    Email = "offline@example.com",
                    Password = Password
                });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var user =
            await response.Content
                .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);

        Assert.False(
            await IsConfirmedAsync(user.Id));

        Assert.False(mailbox.TryRead(out _));
    }

    // ----------------------------------------
    // Resend confirmation
    // ----------------------------------------

    [Fact]
    public async Task Resend_AccountsReceiveSameResponse()
    {
        using var client =
            await CreateCsrfClientAsync();

        using var unknown =
            await ResendAsync(
                client,
                MissingEmail);

        using var confirmed =
            await ResendAsync(
                client,
                ConfirmedEmail);

        using var unconfirmed =
            await ResendAsync(
                client,
                Email);

        Assert.Equal(
            HttpStatusCode.Accepted,
            unknown.StatusCode);

        Assert.Equal(
            HttpStatusCode.Accepted,
            confirmed.StatusCode);

        Assert.Equal(
            HttpStatusCode.Accepted,
            unconfirmed.StatusCode);

        var expected =
            await unconfirmed.Content
                .ReadAsStringAsync();

        Assert.Equal(
            expected,
            await unknown.Content
                .ReadAsStringAsync());

        Assert.Equal(
            expected,
            await confirmed.Content
                .ReadAsStringAsync());

        Assert.True(
            unconfirmed.Headers.CacheControl
                ?.NoStore == true);

        // The worker is FIFO, and the eligible
        // request was submitted last.
        await ReadConfirmationTokenAsync(
            Email,
            userId);

        Assert.False(mailbox.TryRead(out _));
    }

    [Fact]
    public async Task Resend_DisabledEmail_ReturnsUnavailable()
    {
        host.Services
            .GetRequiredService<IOptions<EmailOptions>>()
            .Value.Enabled = false;

        using var client =
            await CreateCsrfClientAsync();

        using var existing =
            await ResendAsync(client, Email);

        using var unknown =
            await ResendAsync(client, MissingEmail);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            existing.StatusCode);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            unknown.StatusCode);

        var problem = await existing.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            "EMAIL_DELIVERY_UNAVAILABLE",
            problem.GetProperty("code").GetString());

        Assert.False(mailbox.TryRead(out _));
    }

    [Fact]
    public async Task Resend_IpQuota_ReturnsTooManyRequests()
    {
        using var client =
            await CreateCsrfClientAsync();

        for (var index = 0; index < 3; index++)
        {
            using var response =
                await ResendAsync(
                    client,
                    $"missing{index}@example.com");

            Assert.Equal(
                HttpStatusCode.Accepted,
                response.StatusCode);
        }

        using var rejected =
            await ResendAsync(client, Email);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(
            rejected.Headers.RetryAfter?.Delta >
            TimeSpan.Zero);

        Assert.True(
            rejected.Headers.CacheControl
                ?.NoStore == true);
    }

    [Theory]
    [InlineData(Email)]
    [InlineData(MissingEmail)]
    public async Task Resend_AccountQuota_ReturnsCorrectHttpResponse(
        string email)
    {
        var queue = host.Services
            .GetRequiredService<EmailConfirmationQueue>();

        using var scope = host.Services.CreateScope();

        var normalizer = scope.ServiceProvider
            .GetRequiredService<ILookupNormalizer>();

        var normalized =
            normalizer.NormalizeEmail(email)!;

        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(
                RecoveryAdmission.Accepted,
                queue.TryEnqueue(normalized, out _));
        }

        using var client =
            await CreateCsrfClientAsync();

        using var rejected =
            await ResendAsync(
                client,
                email.ToUpperInvariant());

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(
            rejected.Headers.RetryAfter?.Delta >
            TimeSpan.Zero);

        Assert.True(
            rejected.Headers.CacheControl
                ?.NoStore == true);

        var problem = await rejected.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            "RATE_LIMITED",
            problem.GetProperty("code").GetString());

        using var other =
            await ResendAsync(
                client,
                OtherEmail);

        Assert.Equal(
            HttpStatusCode.Accepted,
            other.StatusCode);

        // Confirmation quotas must not consume
        // password recovery quotas.
        var recoveryQueue = host.Services
            .GetRequiredService<PasswordRecoveryQueue>();

        Assert.Equal(
            RecoveryAdmission.Accepted,
            recoveryQueue.TryEnqueue(normalized, out _));
    }

    [Fact]
    public async Task Resend_DeliveryFailure_WorkerContinues()
    {
        mailbox.FailNextSend();

        using var client =
            await CreateCsrfClientAsync();

        using var first =
            await ResendAsync(client, Email);

        using var second =
            await ResendAsync(client, OtherEmail);

        Assert.Equal(
            HttpStatusCode.Accepted,
            first.StatusCode);

        Assert.Equal(
            HttpStatusCode.Accepted,
            second.StatusCode);

        await ReadConfirmationTokenAsync(
            OtherEmail,
            otherUserId);

        Assert.Equal(
            1,
            mailbox.FailureCount);
    }

    // ----------------------------------------
    // Confirmation token validation
    // ----------------------------------------

    [Theory]
    [InlineData("invalid")]
    [InlineData("wrong-user")]
    [InlineData("missing-user")]
    [InlineData("password-reset-token")]
    public async Task Confirm_InvalidTokenOrUser_ReturnsBadRequest(
        string scenario)
    {
        var targetId = scenario switch
        {
            "wrong-user" => otherUserId,
            "missing-user" => Guid.NewGuid(),
            _ => userId
        };

        var token = scenario == "invalid"
            ? "invalid-token"
            : await GenerateTokenAsync(
                userId,
                passwordReset:
                    scenario == "password-reset-token");

        using var client =
            await CreateCsrfClientAsync();

        using var response =
            await ConfirmAsync(
                client,
                targetId,
                token);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var problem = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            "EMAIL_CONFIRMATION_FAILED",
            problem.GetProperty("code").GetString());

        Assert.False(
            await IsConfirmedAsync(userId));

        Assert.False(
            await IsConfirmedAsync(otherUserId));
    }

    [Fact]
    public async Task Confirm_ExpiredToken_ReturnsBadRequest()
    {
        var token =
            await GenerateTokenAsync(userId);

        var options = host.Services
            .GetRequiredService<
                IOptions<EmailConfirmationTokenOptions>>();

        Assert.Equal(
            TimeSpan.FromHours(24),
            options.Value.TokenLifespan);

        // Simulated expiration in this test host.
        options.Value.TokenLifespan =
            TimeSpan.FromSeconds(-1);

        using var client =
            await CreateCsrfClientAsync();

        using var response =
            await ConfirmAsync(
                client,
                userId,
                token);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.False(
            await IsConfirmedAsync(userId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmationEndpoints_WithoutCsrf_AreRejected(
        bool confirm)
    {
        using var client = CreateClient();

        using var response = confirm
            ? await ConfirmAsync(
                client,
                userId,
                await GenerateTokenAsync(userId))
            : await ResendAsync(
                client,
                Email);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.False(
            await IsConfirmedAsync(userId));

        Assert.False(mailbox.TryRead(out _));
    }

    [Fact]
    public async Task Confirm_IpQuota_ReturnsTooManyRequests()
    {
        using var client =
            await CreateCsrfClientAsync();

        for (var index = 0; index < 10; index++)
        {
            using var response =
                await ConfirmAsync(
                    client,
                    userId,
                    "invalid-token");

            Assert.Equal(
                HttpStatusCode.BadRequest,
                response.StatusCode);
        }

        var validToken =
            await GenerateTokenAsync(userId);

        using var rejected =
            await ConfirmAsync(
                client,
                userId,
                validToken);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(
            rejected.Headers.RetryAfter?.Delta >
            TimeSpan.Zero);

        Assert.False(
            await IsConfirmedAsync(userId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmationEndpoints_InvalidDto_IsRejected(
        bool confirm)
    {
        using var client =
            await CreateCsrfClientAsync();

        using var response = confirm
            ? await client.PostAsJsonAsync(
                ConfirmEndpoint,
                new
                {
                    confirmationToken = "example-token"
                })
            : await ResendAsync(
                client,
                "invalid-email");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Confirm_ConcurrentRequests_OnlyOneSucceeds()
    {
        var token =
            await GenerateTokenAsync(userId);

        using var firstClient =
            await CreateCsrfClientAsync();

        using var secondClient =
            await CreateCsrfClientAsync();

        var firstTask =
            ConfirmAsync(
                firstClient,
                userId,
                token);

        var secondTask =
            ConfirmAsync(
                secondClient,
                userId,
                token);

        var responses =
            await Task.WhenAll(
                firstTask,
                secondTask);

        using var firstResponse = responses[0];

        using var secondResponse = responses[1];

        Assert.Single(
            responses,
            response =>
                response.StatusCode ==
                HttpStatusCode.NoContent);

        Assert.Single(
            responses,
            response =>
                response.StatusCode ==
                HttpStatusCode.BadRequest);

        Assert.True(
            await IsConfirmedAsync(userId));
    }

    [Fact]
    public async Task Reset_ConfirmationToken_IsRejected()
    {
        var token =
            await GenerateTokenAsync(confirmedUserId);

        using var client =
            await CreateCsrfClientAsync();

        using var response =
            await client.PostAsJsonAsync(
                "/api/v1/auth/reset-password",
                new ResetPasswordRequest
                {
                    Email = ConfirmedEmail,
                    ResetToken = token,
                    NewPassword = "NewSecurePass456!"
                });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var scope = host.Services.CreateScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        var user =
            await manager.FindByIdAsync(
                confirmedUserId.ToString());

        Assert.NotNull(user);

        Assert.True(
            await manager.CheckPasswordAsync(
                user,
                Password));
    }

    [Fact]
    public async Task Confirm_AfterSuccessfulConfirmation_OtherLinksRejected()
    {
        using var client =
            await CreateCsrfClientAsync();

        using var firstResend =
            await ResendAsync(client, Email);

        Assert.Equal(
            HttpStatusCode.Accepted,
            firstResend.StatusCode);

        var firstToken =
            await ReadConfirmationTokenAsync(
                Email,
                userId);

        using var secondResend =
            await ResendAsync(client, Email);

        Assert.Equal(
            HttpStatusCode.Accepted,
            secondResend.StatusCode);

        var secondToken =
            await ReadConfirmationTokenAsync(
                Email,
                userId);

        using var firstConfirmation =
            await ConfirmAsync(
                client,
                userId,
                secondToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            firstConfirmation.StatusCode);

        using var replay =
            await ConfirmAsync(
                client,
                userId,
                secondToken);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            replay.StatusCode);

        using var olderLink =
            await ConfirmAsync(
                client,
                userId,
                firstToken);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            olderLink.StatusCode);

        Assert.True(
            await IsConfirmedAsync(userId));
    }

    // ----------------------------------------
    // Test email service
    // ----------------------------------------

    private sealed record CapturedEmail(
        string To,
        string Subject,
        string Body);

    private sealed class CapturingEmailService
        : IEmailService
    {
        private readonly Channel<CapturedEmail> messages =
            Channel.CreateUnbounded<CapturedEmail>();

        private int failNext;

        private int failureCount;

        public int FailureCount =>
            Volatile.Read(ref failureCount);

        public void FailNextSend()
        {
            Interlocked.Exchange(ref failNext, 1);
        }

        public Task SendAsync(
            string to,
            string subject,
            string body,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Interlocked.Exchange(ref failNext, 0) == 1)
            {
                Interlocked.Increment(ref failureCount);

                throw new EmailDeliveryException();
            }

            return messages.Writer.WriteAsync(
                new CapturedEmail(to, subject, body),
                cancellationToken).AsTask();
        }

        public async Task<CapturedEmail> ReadAsync()
        {
            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(15));

            return await messages.Reader.ReadAsync(
                timeout.Token);
        }

        public bool TryRead(out CapturedEmail? message)
        {
            return messages.Reader.TryRead(out message);
        }
    }
}