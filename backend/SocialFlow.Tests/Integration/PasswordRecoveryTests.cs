using System.Net;
using System.Net.Http.Json;
using System.Text;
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
using System.Text.Json;

namespace SocialFlow.Tests.Integration;

public sealed class PasswordRecoveryTests : IAsyncLifetime
{
    private const string Email = "alex@example.com";

    private const string OtherEmail = "other@example.com";

    private const string UnconfirmedEmail =
        "unconfirmed@example.com";

    private const string OldPassword =
        "OldSecurePass123!";

    private const string NewPassword =
        "NewSecurePass456!";

    private const string AnotherPassword =
        "AnotherSecurePass789!";

    private const string ForgotEndpoint =
        "/api/v1/auth/forgot-password";

    private const string ResetEndpoint =
        "/api/v1/auth/reset-password";

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

    private readonly TestEmailService mailbox = new();

    private SocialFlowApiFactory factory = null!;

    private WebApplicationFactory<Program> host = null!;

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

        using var scope =
            host.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var userManager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        await CreateUserAsync(
            userManager,
            Email,
            confirmed: true);

        await CreateUserAsync(
            userManager,
            OtherEmail,
            confirmed: true);

        await CreateUserAsync(
            userManager,
            UnconfirmedEmail,
            confirmed: false);
    }

    public async Task DisposeAsync()
    {
        host?.Dispose();
        factory?.Dispose();

        await postgres.DisposeAsync();
    }

    // --------------------------------------------
    // Test helpers
    // --------------------------------------------

    private static async Task CreateUserAsync(
        UserManager<ApplicationUser> manager,
        string email,
        bool confirmed)
    {
        var id = Guid.NewGuid();

        var user = new ApplicationUser
        {
            Id = id,
            UserName = id.ToString("N"),
            FullName = "Recovery Test User",
            Email = email,
            EmailConfirmed = confirmed
        };

        var result = await manager.CreateAsync(
            user,
            OldPassword);

        Assert.True(result.Succeeded);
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

        var csrf =
            await client.GetFromJsonAsync<CsrfResponse>(
                "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN",
            csrf.CsrfToken);

        return client;
    }

    private static Task<HttpResponseMessage> ForgotAsync(
        HttpClient client,
        string email)
    {
        return client.PostAsJsonAsync(
            ForgotEndpoint,
            new ForgotPasswordRequest
            {
                Email = email
            });
    }

    private static Task<HttpResponseMessage> ResetAsync(
        HttpClient client,
        string email,
        string token,
        string password = NewPassword)
    {
        return client.PostAsJsonAsync(
            ResetEndpoint,
            new ResetPasswordRequest
            {
                Email = email,
                ResetToken = token,
                NewPassword = password
            });
    }

    private async Task<string> GenerateTokenAsync(
        string email = Email)
    {
        using var scope =
            host.Services.CreateScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        var user = await manager.FindByEmailAsync(email);

        Assert.NotNull(user);

        var token =
            await manager.GeneratePasswordResetTokenAsync(
                user);

        return WebEncoders.Base64UrlEncode(
            Encoding.UTF8.GetBytes(token));
    }

    private async Task<bool> CheckPasswordAsync(
        string email,
        string password)
    {
        using var scope =
            host.Services.CreateScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        var user = await manager.FindByEmailAsync(email);

        Assert.NotNull(user);

        return await manager.CheckPasswordAsync(
            user,
            password);
    }

    private async Task<string> ReadResetTokenAsync(
        string expectedEmail = Email)
    {
        var message = await mailbox.ReadAsync();

        Assert.Equal(expectedEmail, message.To);

        Assert.Equal(
            "Reset your SocialFlow AI password",
            message.Subject);

        var link = Assert.Single(
            message.Body.Split(
                '\n',
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries),
            line => line.StartsWith(
                "http://localhost:3000/reset-password#",
                StringComparison.Ordinal));

        var uri = new Uri(link);

        Assert.Equal("localhost", uri.Host);
        Assert.Equal(3000, uri.Port);
        Assert.Equal("/reset-password", uri.AbsolutePath);
        Assert.Equal(string.Empty, uri.Query);

        var fragment = QueryHelpers.ParseQuery(
            uri.Fragment.TrimStart('#'));

        Assert.Equal(
            expectedEmail,
            fragment["email"].ToString());

        var token =
            fragment["resetToken"].ToString();

        Assert.False(
            string.IsNullOrWhiteSpace(token));

        return token;
    }

    // --------------------------------------------
    // Forgot password tests
    // --------------------------------------------

    [Fact]
    public async Task Forgot_ExistingUnknownAndUnconfirmed_ReturnSameResponse()
    {
        using var client = await CreateCsrfClientAsync();

        using var unknown = await ForgotAsync(
            client,
            "missing@example.com");

        using var unconfirmed = await ForgotAsync(
            client,
            UnconfirmedEmail);

        using var existing = await ForgotAsync(
            client,
            Email);

        Assert.Equal(
            HttpStatusCode.Accepted,
            unknown.StatusCode);

        Assert.Equal(
            HttpStatusCode.Accepted,
            unconfirmed.StatusCode);

        Assert.Equal(
            HttpStatusCode.Accepted,
            existing.StatusCode);

        var expected =
            await existing.Content.ReadAsStringAsync();

        Assert.Equal(
            expected,
            await unknown.Content.ReadAsStringAsync());

        Assert.Equal(
            expected,
            await unconfirmed.Content.ReadAsStringAsync());

        Assert.True(
            existing.Headers.CacheControl?.NoStore == true);

        await ReadResetTokenAsync();

        // The worker processes the requests in order.
        // Neither earlier ineligible request may send mail.
        Assert.False(mailbox.TryRead(out _));
    }

    [Fact]
    public async Task Forgot_InvalidEmail_ReturnsBadRequest()
    {
        using var client = await CreateCsrfClientAsync();

        using var response =
            await ForgotAsync(client, "invalid-email");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Forgot_WithoutCsrf_ReturnsBadRequest()
    {
        using var client = CreateClient();

        using var response =
            await ForgotAsync(client, Email);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Forgot_DisabledEmail_ReturnsUnavailable()
    {
        var options = host.Services
            .GetRequiredService<IOptions<EmailOptions>>();

        // Test-only change to this isolated host.
        options.Value.Enabled = false;

        using var client = await CreateCsrfClientAsync();

        using var existing =
            await ForgotAsync(client, Email);

        using var unknown =
            await ForgotAsync(
                client,
                "missing@example.com");

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            existing.StatusCode);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            unknown.StatusCode);

        Assert.False(mailbox.TryRead(out _));
    }

    [Fact]
    public async Task Forgot_IpQuota_ReturnsTooManyRequests()
    {
        using var client = await CreateCsrfClientAsync();

        for (var index = 0; index < 3; index++)
        {
            using var response = await ForgotAsync(
                client,
                $"missing{index}@example.com");

            Assert.Equal(
                HttpStatusCode.Accepted,
                response.StatusCode);
        }

        using var rejected =
            await ForgotAsync(client, Email);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(
            rejected.Headers.Contains("Retry-After"));

        Assert.True(
            rejected.Headers.CacheControl?.NoStore == true);
    }

    [Fact]
    public void Forgot_AccountQuota_LimitsNormalizedEmail()
    {
        var queue = new PasswordRecoveryQueue(
            Options.Create(new EmailOptions
            {
                Enabled = true
            }));

        const string normalizedEmail =
            "ALEX@EXAMPLE.COM";

        for (var index = 0; index < 3; index++)
        {
            var admission = queue.TryEnqueue(
                normalizedEmail,
                out _);

            Assert.Equal(
                RecoveryAdmission.Accepted,
                admission);
        }

        var rejected = queue.TryEnqueue(
            normalizedEmail,
            out var retryAfter);

        Assert.Equal(
            RecoveryAdmission.RateLimited,
            rejected);

        Assert.True(retryAfter > 0);

        var other = queue.TryEnqueue(
            "OTHER@EXAMPLE.COM",
            out _);

        Assert.Equal(
            RecoveryAdmission.Accepted,
            other);
    }

    [Fact]
    public async Task Forgot_DeliveryFailure_WorkerContinues()
    {
        mailbox.FailNextSend();

        using var client = await CreateCsrfClientAsync();

        using var first =
            await ForgotAsync(client, Email);

        using var unknown =
            await ForgotAsync(
                client,
                "missing@example.com");

        using var next =
            await ForgotAsync(client, OtherEmail);

        Assert.Equal(
            HttpStatusCode.Accepted,
            first.StatusCode);

        Assert.Equal(
            HttpStatusCode.Accepted,
            unknown.StatusCode);

        Assert.Equal(
            HttpStatusCode.Accepted,
            next.StatusCode);

        Assert.Equal(
            await first.Content.ReadAsStringAsync(),
            await unknown.Content.ReadAsStringAsync());

        await ReadResetTokenAsync(OtherEmail);

        Assert.Equal(1, mailbox.FailureCount);
    }

    // --------------------------------------------
    // Reset password tests
    // --------------------------------------------

    [Fact]
    public async Task Reset_ValidToken_ChangesPassword()
    {
        using var client = await CreateCsrfClientAsync();

        using var forgot =
            await ForgotAsync(client, Email);

        Assert.Equal(
            HttpStatusCode.Accepted,
            forgot.StatusCode);

        var token = await ReadResetTokenAsync();

        using var response =
            await ResetAsync(client, Email, token);

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        Assert.Empty(
            await response.Content.ReadAsStringAsync());

        Assert.True(
            response.Headers.CacheControl?.NoStore == true);

        Assert.False(
            response.Headers.Contains("Set-Cookie"));

        using var me =
            await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            me.StatusCode);

        using var oldLogin =
            await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginRequest
                {
                    Email = Email,
                    Password = OldPassword
                });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            oldLogin.StatusCode);

        using var newLogin =
            await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginRequest
                {
                    Email = Email,
                    Password = NewPassword
                });

        Assert.Equal(
            HttpStatusCode.OK,
            newLogin.StatusCode);
    }

    [Theory]
    [InlineData(Email, false)]
    [InlineData("missing@example.com", true)]
    [InlineData(OtherEmail, true)]
    public async Task Reset_InvalidTokenOrAccount_ReturnsBadRequest(
            string email,
            bool useValidToken)
    {
        using var client = await CreateCsrfClientAsync();

        var token = useValidToken
            ? await GenerateTokenAsync()
            : "invalid-token";

        using var response =
            await ResetAsync(client, email, token);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.True(
            await CheckPasswordAsync(
                Email,
                OldPassword));

        Assert.True(
            await CheckPasswordAsync(
                OtherEmail,
                OldPassword));
    }

    [Fact]
    public async Task Reset_ExpiredToken_ReturnsBadRequest()
    {
        var token = await GenerateTokenAsync();

        var options = host.Services
            .GetRequiredService<
                IOptions<PasswordResetTokenOptions>>();

        Assert.Equal(
            TimeSpan.FromMinutes(30),
            options.Value.TokenLifespan);

        // Simulate expiration without waiting 30 minutes.
        options.Value.TokenLifespan =
            TimeSpan.FromSeconds(-1);

        using var client = await CreateCsrfClientAsync();

        using var response =
            await ResetAsync(client, Email, token);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.True(
            await CheckPasswordAsync(
                Email,
                OldPassword));
    }

    [Fact]
    public async Task Reset_WeakPassword_ReturnsBadRequest()
    {
        var token = await GenerateTokenAsync();

        using var client = await CreateCsrfClientAsync();

        using var response = await ResetAsync(
            client,
            Email,
            token,
            "abcdefghijkl");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.True(
            await CheckPasswordAsync(
                Email,
                OldPassword));

        // Failed validation must not consume the token.
        using var valid =
            await ResetAsync(client, Email, token);

        Assert.Equal(
            HttpStatusCode.NoContent,
            valid.StatusCode);
    }

    [Fact]
    public async Task Reset_ReusedToken_ReturnsBadRequest()
    {
        var token = await GenerateTokenAsync();

        using var client = await CreateCsrfClientAsync();

        using var first =
            await ResetAsync(client, Email, token);

        Assert.Equal(
            HttpStatusCode.NoContent,
            first.StatusCode);

        using var second = await ResetAsync(
            client,
            Email,
            token,
            AnotherPassword);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            second.StatusCode);

        Assert.True(
            await CheckPasswordAsync(
                Email,
                NewPassword));

        Assert.False(
            await CheckPasswordAsync(
                Email,
                AnotherPassword));
    }

    [Fact]
    public async Task Reset_WithoutCsrf_ReturnsBadRequest()
    {
        var token = await GenerateTokenAsync();

        using var client = CreateClient();

        using var response =
            await ResetAsync(client, Email, token);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.True(
            await CheckPasswordAsync(
                Email,
                OldPassword));
    }

    [Fact]
    public async Task Reset_Quota_ReturnsTooManyRequests()
    {
        using var client = await CreateCsrfClientAsync();

        for (var index = 0; index < 10; index++)
        {
            using var response = await ResetAsync(
                client,
                Email,
                "invalid-token");

            Assert.Equal(
                HttpStatusCode.BadRequest,
                response.StatusCode);
        }

        var token = await GenerateTokenAsync();

        using var rejected =
            await ResetAsync(client, Email, token);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(
            rejected.Headers.Contains("Retry-After"));

        Assert.True(
            await CheckPasswordAsync(
                Email,
                OldPassword));
    }

    [Fact]
    public async Task Reset_UnconfirmedUser_IsRejected()
    {
        var token = await GenerateTokenAsync(
            UnconfirmedEmail);

        using var client = await CreateCsrfClientAsync();

        using var response = await ResetAsync(
            client,
            UnconfirmedEmail,
            token);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.True(
            await CheckPasswordAsync(
                UnconfirmedEmail,
                OldPassword));
    }

    // --------------------------------------------
    // Isolated test email service
    // --------------------------------------------

    private sealed record CapturedEmail(
        string To,
        string Subject,
        string Body);

    private sealed class TestEmailService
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
            cancellationToken
                .ThrowIfCancellationRequested();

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

    [Theory]
    [InlineData(Email)]
    [InlineData("missing@example.com")]
    public async Task Forgot_AccountQuota_ReturnsCorrectHttpResponse(
    string email)
    {
        var queue = host.Services
            .GetRequiredService<PasswordRecoveryQueue>();

        using var scope =
            host.Services.CreateScope();

        var normalizer = scope.ServiceProvider
            .GetRequiredService<ILookupNormalizer>();

        var normalizedEmail =
            normalizer.NormalizeEmail(email)!;

        // Exhaust the account quota independently
        // of the HTTP IP quota.
        for (var index = 0; index < 3; index++)
        {
            var admission = queue.TryEnqueue(
                normalizedEmail,
                out _);

            Assert.Equal(
                RecoveryAdmission.Accepted,
                admission);
        }

        using var client =
            await CreateCsrfClientAsync();

        using var rejected = await ForgotAsync(
            client,
            email.ToUpperInvariant());

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(
            rejected.Headers.Contains("Retry-After"));

        Assert.True(
            rejected.Headers.RetryAfter?.Delta >
            TimeSpan.Zero);

        Assert.True(
            rejected.Headers.CacheControl?.NoStore == true);

        var problem = await rejected.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            "RATE_LIMITED",
            problem.GetProperty("code").GetString());

        // A different account must still be accepted.
        using var other =
            await ForgotAsync(client, OtherEmail);

        Assert.Equal(
            HttpStatusCode.Accepted,
            other.StatusCode);
    }

    [Fact]
    public async Task Reset_ConcurrentRequests_OnlyOneSucceeds()
    {
        var token = await GenerateTokenAsync();

        using var firstClient =
            await CreateCsrfClientAsync();

        using var secondClient =
            await CreateCsrfClientAsync();

        var firstTask = ResetAsync(
            firstClient,
            Email,
            token,
            NewPassword);

        var secondTask = ResetAsync(
            secondClient,
            Email,
            token,
            AnotherPassword);

        var responses = await Task.WhenAll(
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

        Assert.Equal(
            firstResponse.StatusCode ==
                HttpStatusCode.NoContent,
            await CheckPasswordAsync(
                Email,
                NewPassword));

        Assert.Equal(
            secondResponse.StatusCode ==
                HttpStatusCode.NoContent,
            await CheckPasswordAsync(
                Email,
                AnotherPassword));

        Assert.False(
            await CheckPasswordAsync(
                Email,
                OldPassword));
    }
}