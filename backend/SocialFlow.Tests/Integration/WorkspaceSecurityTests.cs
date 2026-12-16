using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class WorkspaceSecurityTests : IAsyncLifetime
{
    private const string OwnerEmail = "owner@example.test";
    private const string OtherEmail = "other@example.test";
    private const string Password = "ExamplePass123!";

    private readonly Guid ownerId = Guid.NewGuid();
    private readonly Guid otherUserId = Guid.NewGuid();

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_security_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

    private SocialFlowApiFactory factory = null!;

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();

        factory = new SocialFlowApiFactory(
            postgres.GetConnectionString());

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        await CreateUserAsync(
            userManager, ownerId, OwnerEmail);

        await CreateUserAsync(
            userManager, otherUserId, OtherEmail);
    }

    public async Task DisposeAsync()
    {
        factory?.Dispose();

        await postgres.DisposeAsync();
    }

    private static async Task CreateUserAsync(
        UserManager<ApplicationUser> manager,
        Guid id,
        string email)
    {
        var result = await manager.CreateAsync(
            new ApplicationUser
            {
                Id = id,
                UserName = id.ToString("N"),
                Email = email,
                FullName = "Workspace Test User",
                EmailConfirmed = true
            },
            Password);

        Assert.True(result.Succeeded);
    }

    private HttpClient CreateClient(
        bool handleCookies = true)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = handleCookies,
                AllowAutoRedirect = false
            });
    }

    private static async Task<string> GetCsrfAsync(
        HttpClient client)
    {
        var response = await client
            .GetFromJsonAsync<CsrfResponse>(
                "/api/v1/auth/csrf");

        Assert.NotNull(response);

        Assert.False(
            string.IsNullOrWhiteSpace(response.CsrfToken));

        return response.CsrfToken;
    }

    private static async Task LoginAsync(
        HttpClient client,
        string email,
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
                Email = email,
                Password = Password
            });

        using var response = await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        using var session = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            session.StatusCode);

        var user = await session.Content
            .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);

        Assert.Equal(email, user.Email);
    }

    private static async Task<HttpResponseMessage>
        CreateWorkspaceAsync(
            HttpClient client,
            object payload,
            string? csrfToken = null)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/workspaces");

        request.Content = JsonContent.Create(payload);

        if (csrfToken is not null)
        {
            request.Headers.Add(
                "X-CSRF-TOKEN",
                csrfToken);
        }

        return await client.SendAsync(request);
    }

    private async Task AssertNoWorkspacesAsync()
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        Assert.Equal(
            0,
            await db.Workspaces.CountAsync());

        Assert.Equal(
            0,
            await db.WorkspaceMembers.CountAsync());
    }

    private static void AssertNoStore(
        HttpResponseMessage response)
    {
        Assert.True(
            response.Headers.CacheControl?.NoStore == true);

        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Create_AnonymousUser_Returns401()
    {
        using var client = CreateClient();

        var csrfToken = await GetCsrfAsync(client);

        using var response = await CreateWorkspaceAsync(
            client,
            new { name = "Unauthorized Workspace" },
            csrfToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        AssertNoStore(response);

        await AssertNoWorkspacesAsync();
    }

    [Fact]
    public async Task Create_InvalidCookie_Returns401()
    {
        using var client = CreateClient(
            handleCookies: false);

        client.DefaultRequestHeaders.Add(
            "Cookie",
            "socialflow-dev=invalid-cookie");

        using var response = await CreateWorkspaceAsync(
            client,
            new { name = "Unauthorized Workspace" });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        AssertNoStore(response);

        await AssertNoWorkspacesAsync();
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("invalid")]
    [InlineData("anonymous")]
    public async Task Create_InvalidCsrf_Returns400(
        string tokenType)
    {
        using var client = CreateClient();

        var anonymousToken = await GetCsrfAsync(client);

        await LoginAsync(
            client,
            OwnerEmail,
            anonymousToken);

        // Obtain the current authenticated token.
        await GetCsrfAsync(client);

        string? csrfToken = tokenType switch
        {
            "missing" => null,
            "invalid" => "invalid-csrf-token",
            "anonymous" => anonymousToken,
            _ => throw new ArgumentOutOfRangeException(
                nameof(tokenType))
        };

        using var response = await CreateWorkspaceAsync(
            client,
            new { name = "Rejected Workspace" },
            csrfToken);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        AssertNoStore(response);

        // CSRF rejection must not terminate the session.
        using var session = await client.GetAsync(
            "/api/v1/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            session.StatusCode);

        await AssertNoWorkspacesAsync();
    }

    [Fact]
    public async Task Create_OtherSessionCsrf_Returns400()
    {
        using var ownerClient = CreateClient();

        var ownerAnonymousToken =
            await GetCsrfAsync(ownerClient);

        await LoginAsync(
            ownerClient,
            OwnerEmail,
            ownerAnonymousToken);

        await GetCsrfAsync(ownerClient);

        using var otherClient = CreateClient();

        var otherAnonymousToken =
            await GetCsrfAsync(otherClient);

        await LoginAsync(
            otherClient,
            OtherEmail,
            otherAnonymousToken);

        var otherCsrfToken =
            await GetCsrfAsync(otherClient);

        // Send the other session's token with owner's cookies.
        using var response = await CreateWorkspaceAsync(
            ownerClient,
            new { name = "Rejected Workspace" },
            otherCsrfToken);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        AssertNoStore(response);

        await AssertNoWorkspacesAsync();
    }

    [Fact]
    public async Task Create_AuthenticatedWithCsrf_Returns201()
    {
        using var client = CreateClient();

        var anonymousToken = await GetCsrfAsync(client);

        await LoginAsync(
            client,
            OwnerEmail,
            anonymousToken);

        var csrfToken = await GetCsrfAsync(client);

        using var response = await CreateWorkspaceAsync(
            client,
            new
            {
                name = "  Security Test Workspace  ",
                timeZone = "Europe/Istanbul"
            },
            csrfToken);

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        Assert.Equal(
            "\"rev-1\"",
            response.Headers.ETag?.Tag);

        AssertNoStore(response);

        var body = await response.Content
            .ReadFromJsonAsync<WorkspaceResponse>();

        Assert.NotNull(body);

        Assert.NotEqual(Guid.Empty, body.Id);
        Assert.Equal("Security Test Workspace", body.Name);
        Assert.Equal("Europe/Istanbul", body.TimeZone);
        Assert.Equal("owner", body.CurrentUserRole);
        Assert.Equal(1L, body.Version);

        Assert.Equal(
            DateTimeKind.Utc,
            body.CreatedAtUtc.Kind);

        // Verify the public response contract.
        var json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        Assert.Equal(
            6,
            document.RootElement
                .EnumerateObject()
                .Count());

        // Verify actual database persistence.
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var workspace = await db.Workspaces
            .AsNoTracking()
            .Include(item => item.Members)
            .SingleAsync();

        Assert.Equal(body.Id, workspace.Id);
        Assert.Equal(ownerId, workspace.CreatedByUserId);

        var member = Assert.Single(workspace.Members);

        Assert.Equal(ownerId, member.UserId);
        Assert.Equal(WorkspaceRole.Owner, member.Role);
        Assert.Null(member.RevokedAtUtc);
    }

    [Fact]
    public async Task Create_Overposting_CannotChangeOwnership()
    {
        using var client = CreateClient();

        var anonymousToken = await GetCsrfAsync(client);

        await LoginAsync(
            client,
            OwnerEmail,
            anonymousToken);

        var csrfToken = await GetCsrfAsync(client);

        var forgedWorkspaceId = Guid.NewGuid();

        // Attempt to override server-controlled fields.
        var payload = new
        {
            id = forgedWorkspaceId,
            name = "Overposting Test",
            timeZone = "Europe/Istanbul",

            userId = otherUserId,
            createdByUserId = otherUserId,

            role = "admin",
            currentUserRole = "admin",

            version = 999L,

            members = new[]
            {
                new
                {
                    userId = otherUserId,
                    role = "owner"
                }
            }
        };

        using var response = await CreateWorkspaceAsync(
            client,
            payload,
            csrfToken);

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        AssertNoStore(response);

        var body = await response.Content
            .ReadFromJsonAsync<WorkspaceResponse>();

        Assert.NotNull(body);

        Assert.NotEqual(forgedWorkspaceId, body.Id);
        Assert.Equal("owner", body.CurrentUserRole);
        Assert.Equal(1L, body.Version);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var workspace = await db.Workspaces
            .AsNoTracking()
            .Include(item => item.Members)
            .SingleAsync();

        Assert.Equal(ownerId, workspace.CreatedByUserId);
        Assert.Equal(body.Id, workspace.Id);
        Assert.Equal(1L, workspace.Version);

        var member = Assert.Single(workspace.Members);

        Assert.Equal(ownerId, member.UserId);
        Assert.Equal(WorkspaceRole.Owner, member.Role);

        Assert.False(
            await db.WorkspaceMembers.AnyAsync(
                item => item.UserId == otherUserId));
    }
}