using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SocialFlow.Domain.SocialAccounts;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.YouTube;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class YouTubeTokenLifecycleTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18")
        .WithDatabase("socialflow_token_lifecycle")
        .WithUsername("test_user")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    private readonly Guid _workspaceId = Guid.NewGuid();

    private readonly Guid _accountId = Guid.NewGuid();

    private readonly YouTubeCredentialProtector _protector = new(
        new EphemeralDataProtectionProvider()
    );

    private readonly FakeGoogleHandler _handler = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var db = CreateContext();

        await db.Database.MigrateAsync();

        var userId = Guid.NewGuid();

        var now = DateTime.UtcNow;

        db.Users.Add(
            new ApplicationUser
            {
                Id = userId,
                FullName = "Token Test User",
                UserName = userId.ToString("N"),
                Email = "token@example.test",
                NormalizedEmail = "TOKEN@EXAMPLE.TEST",
                EmailConfirmed = true,
            }
        );

        await db.SaveChangesAsync();

        db.Workspaces.Add(
            new Workspace
            {
                Id = _workspaceId,
                CreatedByUserId = userId,
                Name = "Token Workspace",
                TimeZone = "Europe/Istanbul",
                Version = 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            }
        );

        await db.SaveChangesAsync();

        db.SocialAccounts.Add(
            new SocialAccount
            {
                Id = _accountId,
                WorkspaceId = _workspaceId,
                Provider = "youtube",
                ProviderAccountId = "UC1234567890abcdefghij12",
                DisplayName = "Token Test Channel",
                Status = "connected",
                GrantedScopes = string.Join(" ", YouTubeOAuthOptions.RequiredScopes),
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            }
        );

        db.TokenCredentials.Add(
            new TokenCredential
            {
                SocialAccountId = _accountId,
                WorkspaceId = _workspaceId,

                ProtectedAccessToken = _protector.ProtectAccessToken(
                    _workspaceId,
                    _accountId,
                    "old-access"
                ),

                ProtectedRefreshToken = _protector.ProtectRefreshToken(
                    _workspaceId,
                    _accountId,
                    "old-refresh"
                ),

                AccessTokenExpiresAtUtc = now.AddMinutes(-1),
                UpdatedAtUtc = now,
            }
        );

        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        _handler.Dispose();

        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Valid_access_token_does_not_call_google()
    {
        await using var db = CreateContext();

        await db.TokenCredentials.ExecuteUpdateAsync(setters =>
            setters.SetProperty(item => item.AccessTokenExpiresAtUtc, DateTime.UtcNow.AddHours(1))
        );

        var result = await CreateService(db).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal(YouTubeTokenStatus.Success, result.Status);

        Assert.Equal("old-access", result.AccessToken);

        Assert.Equal(0, _handler.Calls);
    }

    [Fact]
    public async Task Expired_token_is_refreshed_and_old_refresh_is_preserved()
    {
        await using var db = CreateContext();

        var result = await CreateService(db).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal(YouTubeTokenStatus.Success, result.Status);

        Assert.Equal("new-access", result.AccessToken);

        Assert.Equal(1, _handler.Calls);

        await using var verification = CreateContext();

        var credential = await verification.TokenCredentials.AsNoTracking().SingleAsync();

        Assert.Equal(
            "old-refresh",
            _protector.UnprotectRefreshToken(
                _workspaceId,
                _accountId,
                credential.ProtectedRefreshToken
            )
        );

        Assert.Equal(
            "new-access",
            _protector.UnprotectAccessToken(
                _workspaceId,
                _accountId,
                credential.ProtectedAccessToken
            )
        );

        Assert.True(credential.AccessTokenExpiresAtUtc > DateTime.UtcNow.AddMinutes(50));
    }

    [Fact]
    public async Task Near_expiry_token_is_refreshed()
    {
        await using var db = CreateContext();

        await db.TokenCredentials.ExecuteUpdateAsync(setters =>
            setters.SetProperty(item => item.AccessTokenExpiresAtUtc, DateTime.UtcNow.AddMinutes(2))
        );

        var result = await CreateService(db).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal("new-access", result.AccessToken);

        Assert.Equal(1, _handler.Calls);
    }

    [Fact]
    public async Task Refresh_token_rotation_is_persisted()
    {
        _handler.Rotate = true;

        await using var db = CreateContext();

        var result = await CreateService(db).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal(YouTubeTokenStatus.Success, result.Status);

        await using var verification = CreateContext();

        var credential = await verification.TokenCredentials.AsNoTracking().SingleAsync();

        Assert.Equal(
            "rotated-refresh",
            _protector.UnprotectRefreshToken(
                _workspaceId,
                _accountId,
                credential.ProtectedRefreshToken
            )
        );
    }

    [Fact]
    public async Task Concurrent_refresh_calls_google_only_once()
    {
        _handler.Delay = true;

        await using var first = CreateContext();

        await using var second = CreateContext();

        var results = await Task.WhenAll(
            CreateService(first).GetAccessTokenAsync(_workspaceId, _accountId),
            CreateService(second).GetAccessTokenAsync(_workspaceId, _accountId)
        );

        Assert.All(results, result =>
        {
            Assert.Equal(YouTubeTokenStatus.Success, result.Status);

            Assert.Equal("new-access", result.AccessToken);
        });

        Assert.Equal(1, _handler.Calls);
    }

    [Fact]
    public async Task Invalid_grant_marks_account_expired()
    {
        _handler.InvalidGrant = true;

        await using var db = CreateContext();

        var result = await CreateService(db).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal(YouTubeTokenStatus.ReconnectRequired, result.Status);

        Assert.Null(result.AccessToken);

        await using var verification = CreateContext();

        var account = await verification.SocialAccounts.AsNoTracking().SingleAsync();

        Assert.Equal("expired", account.Status);

        var retry = await CreateService(verification).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal(YouTubeTokenStatus.ReconnectRequired, retry.Status);

        Assert.Equal(1, _handler.Calls);
    }

    [Fact]
    public async Task Temporary_failure_preserves_connection()
    {
        _handler.TemporaryFailure = true;

        await using var db = CreateContext();

        var result = await CreateService(db).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal(YouTubeTokenStatus.TemporaryFailure, result.Status);

        await using var verification = CreateContext();

        var account = await verification.SocialAccounts.AsNoTracking().SingleAsync();

        Assert.Equal("connected", account.Status);

        var credential = await verification.TokenCredentials.AsNoTracking().SingleAsync();

        Assert.Equal(
            "old-refresh",
            _protector.UnprotectRefreshToken(
                _workspaceId,
                _accountId,
                credential.ProtectedRefreshToken
            )
        );
    }

    [Fact]
    public async Task Different_workspace_cannot_obtain_access_token()
    {
        await using var db = CreateContext();

        var result = await CreateService(db).GetAccessTokenAsync(Guid.NewGuid(), _accountId);

        Assert.Equal(YouTubeTokenStatus.Unavailable, result.Status);

        Assert.Null(result.AccessToken);

        Assert.Equal(0, _handler.Calls);
    }

    [Fact]
    public async Task Missing_required_scope_requires_reconnection()
    {
        _handler.MissingScope = true;

        await using var db = CreateContext();

        var result = await CreateService(db).GetAccessTokenAsync(_workspaceId, _accountId);

        Assert.Equal(YouTubeTokenStatus.ReconnectRequired, result.Status);

        await using var verification = CreateContext();

        var account = await verification.SocialAccounts.AsNoTracking().SingleAsync();

        Assert.Equal("expired", account.Status);
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private YouTubeTokenService CreateService(ApplicationDbContext db)
    {
        return new YouTubeTokenService(
            db,
            _protector,
            new FakeHttpClientFactory(_handler),
            Options.Create(
                new YouTubeOAuthOptions
                {
                    Enabled = true,
                    ClientId = "test.apps.googleusercontent.com",
                    ClientSecret = "synthetic-only",
                    RedirectUri = YouTubeOAuthOptions.DevelopmentRedirectUri,
                }
            ),
            TimeProvider.System
        );
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal(YouTubeTokenService.HttpClientName, name);

            return new HttpClient(handler, disposeHandler: false);
        }
    }

    private sealed class FakeGoogleHandler : HttpMessageHandler
    {
        public int Calls;

        public bool Rotate { get; set; }

        public bool InvalidGrant { get; set; }

        public bool TemporaryFailure { get; set; }

        public bool Delay { get; set; }

        public bool MissingScope { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Interlocked.Increment(ref Calls);

            Assert.Equal("https://oauth2.googleapis.com/token", request.RequestUri?.AbsoluteUri);

            Assert.Equal(HttpMethod.Post, request.Method);

            var body = await request.Content!.ReadAsStringAsync(cancellationToken);

            Assert.Contains("grant_type=refresh_token", body);

            Assert.Contains("refresh_token=old-refresh", body);

            if (Delay)
            {
                await Task.Delay(150, cancellationToken);
            }

            if (TemporaryFailure)
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }

            if (InvalidGrant)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = JsonContent.Create(new { error = "invalid_grant" }),
                };
            }

            var payload = new Dictionary<string, object>
            {
                ["access_token"] = "new-access",
                ["token_type"] = "Bearer",
                ["expires_in"] = 3600,
                ["scope"] = MissingScope
                    ? YouTubeOAuthOptions.ReadOnlyScope
                    : string.Join(" ", YouTubeOAuthOptions.RequiredScopes),
            };

            if (Rotate)
            {
                payload["refresh_token"] = "rotated-refresh";
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(payload),
            };
        }
    }
}
