using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.SocialAccounts.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.YouTube;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class YouTubeAccessSecurityTests : IAsyncLifetime
{
    private const string ConnectPath = "/api/v1/social-accounts/youtube/connect";

    private const string CallbackPath = "/api/v1/integrations/youtube/callback";

    private const string Email = "youtube-security@example.test";

    private readonly string _password = $"T!a1{Guid.NewGuid():N}";

    private readonly Guid _userId = Guid.NewGuid();

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18")
        .WithDatabase("socialflow_youtube_security")
        .WithUsername("test_user")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    private readonly BlockExternalRequestsHandler _google = new();

    private SocialFlowApiFactory _original = null!;

    private WebApplicationFactory<Program> _factory = null!;

    private HttpClient _client = null!;

    private Guid _workspaceId;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        _original = new SocialFlowApiFactory(_postgres.GetConnectionString());

        _factory = _original.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                var workers = services
                    .Where(descriptor =>
                        descriptor.ServiceType == typeof(IHostedService)
                        && descriptor.ImplementationType == typeof(YouTubeTokenRefreshWorker)
                    )
                    .ToArray();

                foreach (var worker in workers)
                {
                    services.Remove(worker);
                }

                services.PostConfigure<YouTubeOAuthOptions>(options =>
                {
                    options.Enabled = true;

                    options.ClientId = "security-test.apps.googleusercontent.com";

                    options.ClientSecret = "synthetic-security-test";

                    options.RedirectUri = YouTubeOAuthOptions.DevelopmentRedirectUri;
                });

                services
                    .AddHttpClient<GoogleYouTubeClient>()
                    .ConfigurePrimaryHttpMessageHandler(() => _google);
            });
        });

        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            Id = _userId,
            FullName = "YouTube Security Test",
            UserName = _userId.ToString("N"),
            Email = Email,
            EmailConfirmed = true,
        };

        var result = await manager.CreateAsync(user, _password);

        Assert.True(result.Succeeded);

        _client = CreateClient();

        await LoginAsync();

        await CreateAndSelectWorkspaceAsync();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();

        _factory?.Dispose();

        _original?.Dispose();

        _google.Dispose();

        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Anonymous_user_cannot_start_authorization()
    {
        using var anonymous = CreateClient();

        await RefreshCsrfAsync(anonymous);

        anonymous.DefaultRequestHeaders.Add("X-Workspace-Id", _workspaceId.ToString());

        using var response = await anonymous.PostAsJsonAsync(
            ConnectPath,
            new { returnPath = "/social-accounts" }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        Assert.True(response.Headers.CacheControl?.NoStore);

        await AssertNoAuthorizationCreatedAsync();
    }

    [Fact]
    public async Task Unconfirmed_email_cannot_start_authorization()
    {
        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var changed = await db
            .Users.Where(user => user.Id == _userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.EmailConfirmed, false));

        Assert.Equal(1, changed);

        using var response = await ConnectAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        await AssertNoAuthorizationCreatedAsync();
    }

    [Theory]
    [InlineData(WorkspaceRole.Member)]
    [InlineData(WorkspaceRole.Admin)]
    public async Task Non_owner_cannot_start_authorization(WorkspaceRole role)
    {
        await ChangeRoleAsync(role);

        using var response = await ConnectAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        await AssertNoAuthorizationCreatedAsync();
    }

    [Fact]
    public async Task Revoked_membership_invalidates_pending_authorization()
    {
        var state = await StartAuthorizationAsync();

        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var changed = await db
            .WorkspaceMembers.Where(member =>
                member.WorkspaceId == _workspaceId && member.UserId == _userId
            )
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(member => member.RevokedAtUtc, (DateTime?)DateTime.UtcNow)
            );

        Assert.Equal(1, changed);

        await AssertRejectedCallbackAsync(state);
    }

    [Fact]
    public async Task Owner_demotion_invalidates_pending_authorization()
    {
        var state = await StartAuthorizationAsync();

        await ChangeRoleAsync(WorkspaceRole.Member);

        await AssertRejectedCallbackAsync(state);
    }

    [Fact]
    public async Task Disabled_workspace_invalidates_pending_authorization()
    {
        var state = await StartAuthorizationAsync();

        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var changed = await db
            .Workspaces.Where(workspace => workspace.Id == _workspaceId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    workspace => workspace.DisabledAtUtc,
                    (DateTime?)DateTime.UtcNow
                )
            );

        Assert.Equal(1, changed);

        await AssertRejectedCallbackAsync(state);
    }

    [Fact]
    public async Task Lost_email_confirmation_invalidates_pending_authorization()
    {
        var state = await StartAuthorizationAsync();

        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var changed = await db
            .Users.Where(user => user.Id == _userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.EmailConfirmed, false));

        Assert.Equal(1, changed);

        await AssertRejectedCallbackAsync(state);
    }

    [Fact]
    public async Task Duplicate_callback_parameters_are_rejected()
    {
        var state = await StartAuthorizationAsync();

        using var response = await _client.GetAsync(
            $"{CallbackPath}?state={state}&state={state}&code=test-code"
        );

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

        Assert.Equal(
            "http://localhost:3000/social-accounts?youtube=invalid_state",
            response.Headers.Location?.ToString()
        );

        Assert.Equal(0, _google.Calls);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Callback_with_code_and_error_is_rejected()
    {
        var state = await StartAuthorizationAsync();

        using var response = await _client.GetAsync(
            $"{CallbackPath}?state={state}&code=test-code&error=access_denied"
        );

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

        Assert.Equal(
            "http://localhost:3000/social-accounts?youtube=invalid_request",
            response.Headers.Location?.ToString()
        );

        Assert.Equal(0, _google.Calls);
    }

    private HttpClient CreateClient()
    {
        return _factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                AllowAutoRedirect = false,
            }
        );
    }

    private async Task LoginAsync()
    {
        await RefreshCsrfAsync(_client);

        using var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = Email, password = _password }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await RefreshCsrfAsync(_client);
    }

    private static async Task RefreshCsrfAsync(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.CsrfToken);
    }

    private async Task CreateAndSelectWorkspaceAsync()
    {
        using var creation = await _client.PostAsJsonAsync(
            "/api/v1/workspaces",
            new { name = "YouTube Security Workspace", timeZone = "Europe/Istanbul" }
        );

        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);

        var workspace = await creation.Content.ReadFromJsonAsync<JsonElement>();

        _workspaceId = workspace.GetProperty("id").GetGuid();

        var current = await _client.GetFromJsonAsync<JsonElement>("/api/v1/workspaces/context");

        var version = current.GetProperty("contextVersion").GetInt64();

        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/workspaces/context");

        request.Headers.Add(
            "X-Workspace-Context-Version",
            version.ToString(System.Globalization.CultureInfo.InvariantCulture)
        );

        request.Content = JsonContent.Create(new { workspaceId = _workspaceId });

        using var selected = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);

        _client.DefaultRequestHeaders.Add("X-Workspace-Id", _workspaceId.ToString());
    }

    private Task<HttpResponseMessage> ConnectAsync()
    {
        return _client.PostAsJsonAsync(ConnectPath, new { returnPath = "/social-accounts" });
    }

    private async Task<string> StartAuthorizationAsync()
    {
        using var response = await ConnectAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<AuthorizationUrlResponse>();

        Assert.NotNull(result);

        var uri = new Uri(result.AuthorizationUrl);

        var parameters = QueryHelpers.ParseQuery(uri.Query);

        var state = parameters["state"].ToString();

        Assert.Equal(43, state.Length);

        return state;
    }

    private async Task ChangeRoleAsync(WorkspaceRole role)
    {
        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var changed = await db
            .WorkspaceMembers.Where(member =>
                member.WorkspaceId == _workspaceId && member.UserId == _userId
            )
            .ExecuteUpdateAsync(setters => setters.SetProperty(member => member.Role, role));

        Assert.Equal(1, changed);
    }

    private async Task AssertRejectedCallbackAsync(string state)
    {
        using var response = await _client.GetAsync(
            $"{CallbackPath}?state={state}&code=synthetic-test-code"
        );

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

        Assert.Equal(
            "http://localhost:3000/social-accounts?youtube=invalid_state",
            response.Headers.Location?.ToString()
        );

        Assert.True(response.Headers.CacheControl?.NoStore);

        Assert.Equal(0, _google.Calls);

        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal(0, await db.SocialAccounts.CountAsync());

        Assert.Equal(0, await db.TokenCredentials.CountAsync());
    }

    private async Task AssertNoAuthorizationCreatedAsync()
    {
        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal(0, await db.OAuthStates.CountAsync());

        Assert.Equal(0, _google.Calls);
    }

    private sealed class BlockExternalRequestsHandler : HttpMessageHandler
    {
        public int Calls;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Interlocked.Increment(ref Calls);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
        }
    }
}
