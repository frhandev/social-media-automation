using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.SocialAccounts.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.YouTube;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class YouTubeAuthorizationTests
{
    private const string ConnectPath = "/api/v1/social-accounts/youtube/connect";

    private const string AccountsPath = "/api/v1/social-accounts";

    private const string CallbackPath = "/api/v1/integrations/youtube/callback";

    private const string Email = "youtube-owner@example.test";

    private static readonly string Password = $"T!a1{Guid.NewGuid():N}";

    [Fact]
    public void Protected_tokens_are_isolated_by_purpose_and_workspace()
    {
        var provider = new EphemeralDataProtectionProvider();

        var protector = new YouTubeCredentialProtector(provider);

        var workspace = Guid.NewGuid();

        var account = Guid.NewGuid();

        var protectedToken = protector.ProtectAccessToken(workspace, account, "synthetic-access");

        Assert.NotEqual("synthetic-access", protectedToken);

        Assert.Equal(
            "synthetic-access",
            protector.UnprotectAccessToken(workspace, account, protectedToken)
        );

        Assert.Throws<CryptographicException>(() =>
            protector.UnprotectRefreshToken(workspace, account, protectedToken)
        );

        Assert.Throws<CryptographicException>(() =>
            protector.UnprotectAccessToken(Guid.NewGuid(), account, protectedToken)
        );

        Assert.Throws<CryptographicException>(() =>
            protector.UnprotectAccessToken(workspace, Guid.NewGuid(), protectedToken)
        );
    }

    [Fact]
    public void Verifier_is_bound_to_workspace_context_version()
    {
        var protector = new YouTubeCredentialProtector(new EphemeralDataProtectionProvider());

        var workspace = Guid.NewGuid();

        var state = Guid.NewGuid();

        var value = protector.ProtectVerifier(workspace, state, 4, "synthetic-verifier");

        Assert.Equal("synthetic-verifier", protector.UnprotectVerifier(workspace, state, 4, value));

        Assert.Throws<CryptographicException>(() =>
            protector.UnprotectVerifier(workspace, state, 5, value)
        );
    }

    [Fact]
    public async Task OAuth_flow_validates_security_and_persists_connection()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_oauth_flow")
            .WithUsername("test_user")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .Build();

        await postgres.StartAsync();

        using var original = new SocialFlowApiFactory(postgres.GetConnectionString());

        var google = new FakeGoogleHandler();

        using var factory = original.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<YouTubeOAuthOptions>(options =>
                {
                    options.Enabled = true;

                    options.ClientId = "123-test.apps.googleusercontent.com";

                    options.ClientSecret = "synthetic-only-secret";

                    options.RedirectUri = YouTubeOAuthOptions.DevelopmentRedirectUri;
                });

                services
                    .AddHttpClient<GoogleYouTubeClient>()
                    .ConfigurePrimaryHttpMessageHandler(() => google);
            });
        });

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = Guid.NewGuid().ToString("N"),
            Email = Email,
            FullName = "YouTube Test Owner",
            EmailConfirmed = true,
        };

        var created = await manager.CreateAsync(user, Password);

        Assert.True(created.Succeeded);

        HttpClient NewClient() =>
            factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    HandleCookies = true,
                }
            );

        using var anonymous = NewClient();

        using var owner = NewClient();

        await Login(owner);

        var workspaceA = await CreateWorkspace(owner, "OAuth Workspace A");

        var workspaceB = await CreateWorkspace(owner, "OAuth Workspace B");

        await SelectWorkspace(owner, workspaceA);

        SetWorkspace(owner, workspaceA);

        using (var response = await anonymous.GetAsync(AccountsPath))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        using (var response = await Connect(owner))
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        owner.DefaultRequestHeaders.Add("X-CSRF-TOKEN", "invalid-test-value");

        using (var response = await Connect(owner))
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        await RefreshCsrf(owner);

        using (
            var response = await owner.PostAsJsonAsync(
                ConnectPath,
                new { returnPath = "https://example.org" }
            )
        )
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        SetWorkspace(owner, workspaceB);

        using (var response = await Connect(owner))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        SetWorkspace(owner, workspaceA);

        var firstState = await Start(owner);

        var stored = await db.OAuthStates.AsNoTracking().SingleAsync();

        Assert.NotEqual(firstState, stored.StateHash);

        Assert.Equal(
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(firstState))),
            stored.StateHash
        );

        Assert.NotNull(stored.ProtectedCodeVerifier);

        Assert.Null(stored.ConsumedAtUtc);

        await AssertCallback(owner, firstState, "connected");

        Assert.Equal(1, google.ExchangeCalls);

        Assert.Equal(1, google.ChannelCalls);

        var credential = await db.TokenCredentials.AsNoTracking().SingleAsync();

        Assert.DoesNotContain(FakeGoogleHandler.Access, credential.ProtectedAccessToken);

        Assert.DoesNotContain(FakeGoogleHandler.Refresh, credential.ProtectedRefreshToken);

        var protector = scope.ServiceProvider.GetRequiredService<YouTubeCredentialProtector>();

        Assert.Equal(
            FakeGoogleHandler.Refresh,
            protector.UnprotectRefreshToken(
                credential.WorkspaceId,
                credential.SocialAccountId,
                credential.ProtectedRefreshToken
            )
        );

        var consumed = await db.OAuthStates.AsNoTracking().SingleAsync();

        Assert.NotNull(consumed.ConsumedAtUtc);

        Assert.Null(consumed.ProtectedCodeVerifier);

        await AssertCallback(owner, firstState, "invalid_state");

        Assert.Equal(1, google.ExchangeCalls);

        await AssertCallback(owner, new string('A', 43), "invalid_state");

        using (var response = await owner.GetAsync(AccountsPath))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            Assert.True(response.Headers.CacheControl?.NoStore);

            var body = await response.Content.ReadAsStringAsync();

            Assert.DoesNotContain(FakeGoogleHandler.Access, body);

            Assert.DoesNotContain(FakeGoogleHandler.Refresh, body);

            Assert.DoesNotContain("protectedAccessToken", body);

            Assert.DoesNotContain("protectedRefreshToken", body);

            var accounts = JsonSerializer.Deserialize<SocialAccountResponse[]>(
                body,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
            );

            Assert.NotNull(accounts);

            var account = Assert.Single(accounts);

            Assert.Equal("youtube", account.Platform);

            Assert.Equal("connected", account.Status);

            Assert.Equal("YouTube Test Channel", account.DisplayName);
        }

        var duplicateState = await Start(owner);

        await AssertCallback(owner, duplicateState, "connected");

        Assert.Equal(1, await db.SocialAccounts.CountAsync());

        Assert.Equal(1, await db.TokenCredentials.CountAsync());

        var deniedState = await Start(owner);

        using (
            var response = await owner.GetAsync(
                $"{CallbackPath}?state={deniedState}&error=access_denied"
            )
        )
        {
            Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

            Assert.EndsWith("?youtube=denied", response.Headers.Location!.ToString());
        }

        await AssertCallback(owner, deniedState, "invalid_state");

        var expiredState = await Start(owner);

        var expiredHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(expiredState))
        );

        var previous = DateTime.UtcNow.AddMinutes(-20);

        await db
            .OAuthStates.Where(item => item.StateHash == expiredHash)
            .ExecuteUpdateAsync(setters =>
                setters
                    .SetProperty(item => item.CreatedAtUtc, previous)
                    .SetProperty(item => item.ExpiresAtUtc, previous.AddMinutes(10))
            );

        await AssertCallback(owner, expiredState, "invalid_state");

        var concurrentState = await Start(owner);

        var attempts = await Task.WhenAll(
            owner.GetAsync($"{CallbackPath}?state={concurrentState}&code=test-code"),
            owner.GetAsync($"{CallbackPath}?state={concurrentState}&code=test-code")
        );

        try
        {
            Assert.Single(attempts, response =>
                response
                    .Headers.Location!.ToString()
                    .EndsWith("?youtube=connected", StringComparison.Ordinal)
            );

            Assert.Single(attempts, response =>
                response
                    .Headers.Location!.ToString()
                    .EndsWith("?youtube=invalid_state", StringComparison.Ordinal)
            );
        }
        finally
        {
            foreach (var attempt in attempts)
            {
                attempt.Dispose();
            }
        }

        google.MissingScope = true;

        await AssertCallback(owner, await Start(owner), "authorization_failed");

        google.MissingScope = false;

        google.MissingRefresh = true;

        await AssertCallback(owner, await Start(owner), "offline_access_required");

        google.MissingRefresh = false;

        google.MissingChannel = true;

        await AssertCallback(owner, await Start(owner), "channel_unavailable");

        google.MissingChannel = false;

        var switchedState = await Start(owner);

        await SelectWorkspace(owner, workspaceB);

        SetWorkspace(owner, workspaceB);

        await AssertCallback(owner, switchedState, "invalid_state");

        var otherAccounts = await owner.GetFromJsonAsync<SocialAccountResponse[]>(AccountsPath);

        Assert.NotNull(otherAccounts);

        Assert.Empty(otherAccounts);

        await SelectWorkspace(owner, workspaceA);

        SetWorkspace(owner, workspaceA);

        await AssertCallback(owner, switchedState, "invalid_state");

        var otherSessionState = await Start(owner);

        using var otherSession = NewClient();

        await Login(otherSession);

        await SelectWorkspace(otherSession, workspaceA);

        SetWorkspace(otherSession, workspaceA);

        await AssertCallback(otherSession, otherSessionState, "invalid_state");
    }

    private static async Task Login(HttpClient client)
    {
        await RefreshCsrf(client);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = Email, password = Password }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await RefreshCsrf(client);
    }

    private static async Task RefreshCsrf(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.CsrfToken);
    }

    private static async Task<Guid> CreateWorkspace(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/workspaces",
            new { name, timeZone = "Europe/Istanbul" }
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        return body.GetProperty("id").GetGuid();
    }

    private static async Task SelectWorkspace(HttpClient client, Guid workspaceId)
    {
        var current = await client.GetFromJsonAsync<JsonElement>("/api/v1/workspaces/context");

        var version = current.GetProperty("contextVersion").GetInt64();

        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/workspaces/context");

        request.Headers.Add(
            "X-Workspace-Context-Version",
            version.ToString(System.Globalization.CultureInfo.InvariantCulture)
        );

        request.Content = JsonContent.Create(new { workspaceId });

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static void SetWorkspace(HttpClient client, Guid workspaceId)
    {
        client.DefaultRequestHeaders.Remove("X-Workspace-Id");

        client.DefaultRequestHeaders.Add("X-Workspace-Id", workspaceId.ToString());
    }

    private static Task<HttpResponseMessage> Connect(HttpClient client)
    {
        return client.PostAsJsonAsync(ConnectPath, new { returnPath = "/social-accounts" });
    }

    private static async Task<string> Start(HttpClient client)
    {
        using var response = await Connect(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.True(response.Headers.CacheControl?.NoStore);

        var body = await response.Content.ReadFromJsonAsync<AuthorizationUrlResponse>();

        Assert.NotNull(body);

        var uri = new Uri(body.AuthorizationUrl);

        Assert.Equal("https", uri.Scheme);

        Assert.Equal("accounts.google.com", uri.Host);

        var query = QueryHelpers.ParseQuery(uri.Query);

        Assert.Equal("offline", query["access_type"].ToString());

        Assert.Equal("S256", query["code_challenge_method"].ToString());

        Assert.Equal(YouTubeOAuthOptions.DevelopmentRedirectUri, query["redirect_uri"].ToString());

        Assert.False(query.ContainsKey("client_secret"));

        Assert.False(query.ContainsKey("code_verifier"));

        var state = query["state"].ToString();

        Assert.Equal(43, state.Length);

        return state;
    }

    private static async Task AssertCallback(HttpClient client, string state, string expected)
    {
        using var response = await client.GetAsync($"{CallbackPath}?state={state}&code=test-code");

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

        Assert.True(response.Headers.CacheControl?.NoStore);

        Assert.Equal(
            $"http://localhost:3000/social-accounts?youtube={expected}",
            response.Headers.Location!.ToString()
        );
    }

    private sealed class FakeGoogleHandler : HttpMessageHandler
    {
        public const string Access = "synthetic-google-access-value";

        public const string Refresh = "synthetic-google-refresh-value";

        public int ExchangeCalls;

        public int ChannelCalls;

        public bool MissingScope { get; set; }

        public bool MissingRefresh { get; set; }

        public bool MissingChannel { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.Host == "oauth2.googleapis.com")
            {
                Interlocked.Increment(ref ExchangeCalls);

                Assert.Equal(HttpMethod.Post, request.Method);

                var body = await request.Content!.ReadAsStringAsync(cancellationToken);

                var parameters = QueryHelpers.ParseQuery(body);

                Assert.Equal("authorization_code", parameters["grant_type"].ToString());

                Assert.False(string.IsNullOrWhiteSpace(parameters["code_verifier"].ToString()));

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(
                        new
                        {
                            access_token = Access,
                            refresh_token = MissingRefresh ? null : Refresh,
                            token_type = "Bearer",
                            expires_in = 3600,
                            scope = MissingScope
                                ? YouTubeOAuthOptions.ReadOnlyScope
                                : string.Join(" ", YouTubeOAuthOptions.RequiredScopes),
                        }
                    ),
                };
            }

            if (request.RequestUri?.Host == "www.googleapis.com")
            {
                Interlocked.Increment(ref ChannelCalls);

                Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);

                Assert.Equal(Access, request.Headers.Authorization?.Parameter);

                var items = MissingChannel
                    ? Array.Empty<object>()
                    : new object[]
                    {
                        new
                        {
                            id = "UC1234567890abcdefghij12",
                            snippet = new { title = "YouTube Test Channel" },
                        },
                    };

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { items }),
                };
            }

            throw new InvalidOperationException("Unexpected external HTTP request.");
        }
    }
}
