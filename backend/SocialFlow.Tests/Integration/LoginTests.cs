
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using SocialFlow.Application.Authentication;

namespace SocialFlow.Tests.Integration;

public class LoginTests : IAsyncLifetime
{
    private const string Email = "alex@example.com";
    private const string Password = "ExamplePass123!";

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

    private SocialFlowApiFactory factory = null!;

    private readonly ManualTimeProvider clock = new();

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();

        factory = new SocialFlowApiFactory(
            postgres.GetConnectionString(),
            timeProvider: clock);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var id = Guid.NewGuid();

        var result = await userManager.CreateAsync(
            new ApplicationUser
            {
                Id = id,
                UserName = id.ToString("N"),
                FullName = "Alex Morgan",
                Email = Email,
                EmailConfirmed = false
            },
            Password);

        Assert.True(result.Succeeded);
    }

    public async Task DisposeAsync()
    {
        factory?.Dispose();
        await postgres.DisposeAsync();
    }

    private HttpClient CreateClient()
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                AllowAutoRedirect = false
            });
    }

    private async Task<HttpClient> CreateCsrfClientAsync()
    {
        var client = CreateClient();

        var csrf = await client.GetFromJsonAsync<CsrfResponse>(
            "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN", csrf.CsrfToken);

        return client;
    }

    [Fact]
    public async Task Login_ValidCredentials_CreatesSession()
    {
        using var client = await CreateCsrfClientAsync();

        var before = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized, before.StatusCode);

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = "ALEX@EXAMPLE.COM",
                Password = Password
            });

        Assert.Equal(
            HttpStatusCode.OK, response.StatusCode);

        var user = await response.Content
            .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);
        Assert.Equal(Email, user.Email);
        Assert.False(user.EmailConfirmed);

        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
                value => value.StartsWith(
                    "socialflow-dev=",
                    StringComparison.Ordinal));

        Assert.Contains(
            "httponly", cookie.ToLowerInvariant());

        Assert.Contains(
            "samesite=lax", cookie.ToLowerInvariant());

        var after = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.NoContent, after.StatusCode);
    }

    [Theory]
    [InlineData(Email, "WrongPassword123!")]
    [InlineData("unknown@example.com", Password)]
    public async Task Login_InvalidCredentials_ReturnsUnauthorized(
        string email, string password)
    {
        using var client = await CreateCsrfClientAsync();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = email,
                Password = password
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var problem = await response.Content
            .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.Equal(
            "INVALID_CREDENTIALS",
            problem.GetProperty("code").GetString());

        var session = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            session.StatusCode);
    }

    [Fact]
    public async Task Login_WithoutCsrf_ReturnsBadRequest()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var session = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            session.StatusCode);
    }


    [Fact]
    public async Task Login_FiveFailures_LocksAccount()
    {
        using var client = await CreateCsrfClientAsync();

        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginRequest
                {
                    Email = Email,
                    Password = "WrongPassword123!"
                });

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                response.StatusCode);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByEmailAsync(Email);

            Assert.NotNull(user);

            Assert.True(await userManager.IsLockedOutAsync(user));

            Assert.NotNull(user.LockoutEnd);

            Assert.InRange(
                user.LockoutEnd.Value,
                DateTimeOffset.UtcNow.AddMinutes(14),
                DateTimeOffset.UtcNow.AddMinutes(16));
        }

        var lockedResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            lockedResponse.StatusCode);

        // Simulate lockout expiration without waiting 15 minutes.
        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByEmailAsync(Email);

            Assert.NotNull(user);

            var result = await userManager.SetLockoutEndDateAsync(
                user, DateTimeOffset.UtcNow.AddMinutes(-1));

            Assert.True(result.Succeeded);
        }

        var unlockedResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(
            HttpStatusCode.OK,
            unlockedResponse.StatusCode);
    }


    [Fact]
    public async Task Login_Success_ResetsFailedAttemptCount()
    {
        using var client = await CreateCsrfClientAsync();

        for (var i = 0; i < 2; i++)
        {
            var failed = await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginRequest
                {
                    Email = Email,
                    Password = "WrongPassword123!"
                });

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                failed.StatusCode);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByEmailAsync(Email);

            Assert.NotNull(user);
            Assert.Equal(2, user.AccessFailedCount);
        }

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var verificationScope =
            factory.Services.CreateScope();

        var userManager = verificationScope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var verifiedUser =
            await userManager.FindByEmailAsync(Email);

        Assert.NotNull(verifiedUser);
        Assert.Equal(0, verifiedUser.AccessFailedCount);
    }


    [Fact]
    public async Task Login_ExceedingLimit_ReturnsTooManyRequests()
    {
        using var client = await CreateCsrfClientAsync();

        for (var i = 0; i < 10; i++)
        {
            var response = await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginRequest
                {
                    Email = $"unknown{i}@example.com",
                    Password = Password
                });

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                response.StatusCode);
        }

        // Untrusted forwarded IP must not bypass the limiter.
        client.DefaultRequestHeaders.Add(
            "X-Forwarded-For", "192.0.2.10");

        var rejected = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(rejected.Headers.Contains("Retry-After"));

        var problem = await rejected.Content
            .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.Equal(
            "RATE_LIMITED",
            problem.GetProperty("code").GetString());

        var session = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            session.StatusCode);
    }


    private async Task<HttpClient> CreateSignedInClientAsync()
    {
        var client = await CreateCsrfClientAsync();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        return client;
    }


    [Fact]
    public async Task Me_WithoutCookie_ReturnsUnauthorized()
    {
        using var client = CreateClient();

        var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Null(response.Headers.Location);

        Assert.True(
            response.Headers.CacheControl?.NoStore == true);

        var problem = await response.Content
            .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.Equal(
            "UNAUTHORIZED",
            problem.GetProperty("code").GetString());
    }



    [Fact]
    public async Task Me_Authenticated_ReturnsCurrentUser()
    {
        using var client = await CreateSignedInClientAsync();

        var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        var user = JsonSerializer.Deserialize<UserResponse>(
            body,
            new JsonSerializerOptions(
                JsonSerializerDefaults.Web));

        Assert.NotNull(user);
        Assert.Equal(Email, user.Email);
        Assert.Equal("Alex Morgan", user.FullName);
        Assert.False(user.EmailConfirmed);

        Assert.True(
            response.Headers.CacheControl?.NoStore == true);

        using var document = JsonDocument.Parse(body);

        var fields = document.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name)
            .ToArray();

        Assert.Equal(
            new[] { "email", "emailConfirmed", "fullName", "id" },
            fields);
    }



    [Fact]
    public async Task Me_InvalidCookie_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = false,
                AllowAutoRedirect = false
            });

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Cookie",
            "socialflow-dev=invalid-ticket");

        var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Null(response.Headers.Location);
    }


    [Fact]
    public async Task Me_ReturnsUpdatedUserData()
    {
        using var client = await CreateSignedInClientAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByEmailAsync(Email);

            Assert.NotNull(user);

            user.FullName = "Updated Name";
            user.EmailConfirmed = true;

            var result = await manager.UpdateAsync(user);

            Assert.True(result.Succeeded);
        }

        var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var currentUser = await response.Content
            .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(currentUser);
        Assert.Equal("Updated Name", currentUser.FullName);
        Assert.True(currentUser.EmailConfirmed);
    }


    [Fact]
    public async Task Me_DeletedUser_ReturnsUnauthorized()
    {
        using var client = await CreateSignedInClientAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByEmailAsync(Email);

            Assert.NotNull(user);

            var result = await manager.DeleteAsync(user);

            Assert.True(result.Succeeded);
        }

        var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    private async Task<string> GetLogoutCsrfTokenAsync(
        HttpClient client)
    {
        var csrf = await client.GetFromJsonAsync<CsrfResponse>(
            "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        return csrf.CsrfToken;
    }

    private async Task<HttpResponseMessage> PostLogoutAsync(
        HttpClient client,
        string? csrfToken = null)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/auth/logout");

        if (csrfToken is not null)
        {
            request.Headers.Add(
                "X-CSRF-TOKEN",
                csrfToken);
        }

        return await client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> LoginForLogoutAsync(
    HttpClient client,
    string csrfToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/auth/login");

        request.Headers.Add(
            "X-CSRF-TOKEN",
            csrfToken);

        request.Content = JsonContent.Create(
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Logout_Authenticated_ReturnsNoContent()
    {
        using var client = await CreateSignedInClientAsync();

        using var before = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        var csrfToken = await GetLogoutCsrfTokenAsync(client);

        using var response = await PostLogoutAsync(
            client,
            csrfToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        Assert.Null(response.Headers.Location);

        Assert.True(
            response.Headers.CacheControl?.NoStore == true);

        Assert.Empty(
            await response.Content.ReadAsByteArrayAsync());

        var cookieHeader = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            header => header.StartsWith(
                "socialflow-dev=",
                StringComparison.Ordinal));

        var cookie =
            Microsoft.Net.Http.Headers.SetCookieHeaderValue
                .Parse(cookieHeader);

        Assert.True(
            (cookie.Expires.HasValue &&
             cookie.Expires.Value <= DateTimeOffset.UtcNow)
            ||
            (cookie.MaxAge.HasValue &&
             cookie.MaxAge.Value <= TimeSpan.Zero));

        using var after = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            after.StatusCode);
    }

    [Fact]
    public async Task Logout_WithoutCookie_ReturnsUnauthorized()
    {
        using var client = CreateClient();

        var csrfToken = await GetLogoutCsrfTokenAsync(client);

        using var response = await PostLogoutAsync(
            client,
            csrfToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Null(response.Headers.Location);

        Assert.True(
            response.Headers.CacheControl?.NoStore == true);
    }

    [Fact]
    public async Task Logout_WithoutCsrfToken_ReturnsBadRequest()
    {
        using var client = await CreateSignedInClientAsync();

        using var response = await PostLogoutAsync(client);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var session = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            session.StatusCode);
    }


    [Fact]
    public async Task Logout_InvalidCsrfToken_ReturnsBadRequest()
    {
        using var client = await CreateSignedInClientAsync();

        await GetLogoutCsrfTokenAsync(client);

        using var response = await PostLogoutAsync(
            client,
            "invalid-csrf-token");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var session = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            session.StatusCode);
    }

    [Fact]
    public async Task Logout_AnonymousCsrfToken_ReturnsBadRequest()
    {
        using var client = CreateClient();

        var anonymousToken =
            await GetLogoutCsrfTokenAsync(client);

        using var login = await LoginForLogoutAsync(
            client,
            anonymousToken);

        Assert.Equal(
            HttpStatusCode.OK,
            login.StatusCode);

        using var response = await PostLogoutAsync(
            client,
            anonymousToken);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var session = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            session.StatusCode);
    }

    [Fact]
    public async Task Logout_AlreadySignedOut_ReturnsUnauthorized()
    {
        using var client = await CreateSignedInClientAsync();

        var authenticatedToken =
            await GetLogoutCsrfTokenAsync(client);

        using var firstLogout = await PostLogoutAsync(
            client,
            authenticatedToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            firstLogout.StatusCode);

        var anonymousToken =
            await GetLogoutCsrfTokenAsync(client);

        using var secondLogout = await PostLogoutAsync(
            client,
            anonymousToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            secondLogout.StatusCode);

        Assert.Null(secondLogout.Headers.Location);
    }

    [Fact]
    public async Task Logout_UserCanLoginAgain()
    {
        using var client = await CreateSignedInClientAsync();

        var authenticatedToken =
            await GetLogoutCsrfTokenAsync(client);

        using var logout = await PostLogoutAsync(
            client,
            authenticatedToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var before = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            before.StatusCode);

        var anonymousToken =
            await GetLogoutCsrfTokenAsync(client);

        using var login = await LoginForLogoutAsync(
            client,
            anonymousToken);

        Assert.Equal(
            HttpStatusCode.OK,
            login.StatusCode);

        using var session = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            session.StatusCode);

        var user = await session.Content
            .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);
        Assert.Equal(Email, user.Email);
    }

    private static string ExtractAuthenticationCookie(
    HttpResponseMessage response)
    {
        var header = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                "socialflow-dev=",
                StringComparison.Ordinal));

        return header.Split(';', 2)[0];
    }

    private HttpClient CreateReplayClient(string cookie)
    {
        var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = false,
                AllowAutoRedirect = false
            });

        client.DefaultRequestHeaders
            .TryAddWithoutValidation("Cookie", cookie);

        return client;
    }

    private AuthenticationTicket ReadAuthenticationTicket(
        string cookie)
    {
        using var scope = factory.Services.CreateScope();

        var options = scope.ServiceProvider
            .GetRequiredService<
                IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);

        var value = cookie.Split('=', 2)[1];

        var ticket = options.TicketDataFormat
            .Unprotect(value);

        Assert.NotNull(ticket);

        return ticket;
    }

    private static Guid ReadSessionId(
        AuthenticationTicket ticket)
    {
        var claim = ticket.Principal.FindFirst(
            SessionClaims.SessionIdClaimType);

        Assert.NotNull(claim);

        return Guid.Parse(claim.Value);
    }

    [Fact]
    public async Task SessionHttp_Logout_RejectsReplayedCookie()
    {
        using var client = await CreateCsrfClientAsync();

        using var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var cookie = ExtractAuthenticationCookie(login);

        var sessionId = ReadSessionId(
            ReadAuthenticationTicket(cookie));

        using var replayClient = CreateReplayClient(cookie);

        using var before = await replayClient.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var csrf = await GetLogoutCsrfTokenAsync(client);

        using var logout = await PostLogoutAsync(client, csrf);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var replay = await replayClient.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            replay.StatusCode);

        Assert.Null(replay.Headers.Location);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var session = await db.AuthenticationSessions
            .SingleAsync(item =>
                item.SessionId == sessionId);

        var context = await db.WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.NotNull(session.RevokedAtUtc);
        Assert.NotNull(context.RetiredAtUtc);
    }

    [Fact]
    public async Task SessionHttp_Logout_DoesNotRevokeOtherSession()
    {
        using var first = await CreateSignedInClientAsync();
        using var second = await CreateSignedInClientAsync();

        var csrf = await GetLogoutCsrfTokenAsync(first);

        using var logout = await PostLogoutAsync(first, csrf);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var firstResponse = await first.GetAsync(
            "/api/v1/auth/me");

        using var secondResponse = await second.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            firstResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            secondResponse.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var sessions = await db.AuthenticationSessions
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.Single(
            sessions,
            item => item.RevokedAtUtc != null);

        Assert.Single(
            sessions,
            item => item.RevokedAtUtc == null);
    }

    [Fact]
    public async Task SessionHttp_SlidingExpiration_RenewsSession()
    {
        using var client = await CreateCsrfClientAsync();

        using var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var originalCookie =
            ExtractAuthenticationCookie(login);

        var originalTicket =
            ReadAuthenticationTicket(originalCookie);

        var sessionId = ReadSessionId(originalTicket);

        clock.Advance(TimeSpan.FromHours(5));

        using var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var renewedCookie =
            ExtractAuthenticationCookie(response);

        var renewedTicket =
            ReadAuthenticationTicket(renewedCookie);

        Assert.Equal(
            sessionId,
            ReadSessionId(renewedTicket));

        Assert.NotNull(originalTicket.Properties.ExpiresUtc);
        Assert.NotNull(renewedTicket.Properties.ExpiresUtc);

        Assert.True(
            renewedTicket.Properties.ExpiresUtc >
            originalTicket.Properties.ExpiresUtc);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var session = await db.AuthenticationSessions
            .SingleAsync(item =>
                item.SessionId == sessionId);

        var context = await db.WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(
            session.ExpiresAtUtc,
            context.ExpiresAtUtc);

        var cookieExpiration =
            renewedTicket.Properties.ExpiresUtc
                .GetValueOrDefault().UtcDateTime;

        Assert.InRange(
            (session.ExpiresAtUtc - cookieExpiration)
                .Duration(),
            TimeSpan.Zero,
            TimeSpan.FromSeconds(1));

        Assert.Equal(0L, context.ContextVersion);
    }
    [Fact]
    public async Task SessionHttp_ExpiredTicket_ReturnsUnauthorized()
    {
        using var client = await CreateSignedInClientAsync();

        clock.Advance(TimeSpan.FromHours(9));

        using var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task SessionHttp_ServerRevocation_RejectsCookie()
    {
        using var client = await CreateSignedInClientAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var session = await db.AuthenticationSessions
                .SingleAsync();

            var service = scope.ServiceProvider
                .GetRequiredService<IAuthenticationSessionService>();

            await service.RevokeAsync(
                session.UserId,
                session.SessionId);
        }

        using var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task SessionHttp_SecurityStampChanged_RejectsCookie()
    {
        using var client = await CreateSignedInClientAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<
                    UserManager<ApplicationUser>>();

            var user = await manager.FindByEmailAsync(Email);

            Assert.NotNull(user);

            var result =
                await manager.UpdateSecurityStampAsync(user);

            Assert.True(result.Succeeded);
        }

        clock.Advance(TimeSpan.FromMinutes(31));

        using var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        using var verificationScope =
            factory.Services.CreateScope();

        var db = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var session = await db.AuthenticationSessions
            .SingleAsync();

        var context = await db.WorkspaceContexts
            .SingleAsync();

        Assert.NotNull(session.RevokedAtUtc);
        Assert.NotNull(context.RetiredAtUtc);
    }

    [Fact]
    public async Task SessionHttp_LegacyCookie_ReturnsUnauthorized()
    {
        using var scope = factory.Services.CreateScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var signInManager = scope.ServiceProvider
            .GetRequiredService<SignInManager<ApplicationUser>>();

        var user = await manager.FindByEmailAsync(Email);

        Assert.NotNull(user);

        var principal = await signInManager
            .CreateUserPrincipalAsync(user);

        Assert.Null(principal.FindFirst(
            SessionClaims.SessionIdClaimType));

        var ticket = new AuthenticationTicket(
            principal,
            new AuthenticationProperties
            {
                IssuedUtc = clock.GetUtcNow(),
                ExpiresUtc = clock.GetUtcNow().AddHours(8),
                IsPersistent = false
            },
            IdentityConstants.ApplicationScheme);

        var options = scope.ServiceProvider
            .GetRequiredService<
                IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);

        var protectedTicket =
            options.TicketDataFormat.Protect(ticket);

        using var client = CreateReplayClient(
            $"socialflow-dev={protectedTicket}");

        using var response = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Null(response.Headers.Location);
    }
}
