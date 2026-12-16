using System.Net;
using System.Net.Http.Json;
using System.Text;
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
using SocialFlow.Application.Workspaces;

namespace SocialFlow.Tests.Integration;

public sealed class WorkspaceApiIntegrationTests : IAsyncLifetime
{
    private const string Email = "workspace@example.test";
    private const string Password = "ExamplePass123!";

    private const string WorkspaceEndpoint =
        "/api/v1/workspaces";

    private readonly Guid userId = Guid.NewGuid();

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_workspace_api_test")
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

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var result = await manager.CreateAsync(
            new ApplicationUser
            {
                Id = userId,
                FullName = "Workspace Test User",
                UserName = userId.ToString("N"),
                Email = Email,
                EmailConfirmed = true
            },
            Password);

        Assert.True(result.Succeeded);
    }

    public async Task DisposeAsync()
    {
        factory?.Dispose();

        await postgres.DisposeAsync();
    }

    // HTTP client with cookie handling.
    private HttpClient CreateClient()
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                AllowAutoRedirect = false
            });
    }

    private static async Task<string> GetCsrfAsync(
        HttpClient client)
    {
        var csrf = await client
            .GetFromJsonAsync<CsrfResponse>(
                "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        Assert.False(
            string.IsNullOrWhiteSpace(csrf.CsrfToken));

        return csrf.CsrfToken;
    }

    private async Task<string> SignInAsync(
        HttpClient client)
    {
        var anonymousToken = await GetCsrfAsync(client);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/auth/login");

        request.Headers.Add(
            "X-CSRF-TOKEN",
            anonymousToken);

        request.Content = JsonContent.Create(
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        using var response = await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var user = await response.Content
            .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);
        Assert.Equal(userId, user.Id);

        return await GetCsrfAsync(client);
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string csrfToken,
        string json)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            WorkspaceEndpoint);

        request.Headers.Add(
            "X-CSRF-TOKEN",
            csrfToken);

        request.Content = new StringContent(
            json,
            Encoding.UTF8,
            "application/json");

        return await client.SendAsync(request);
    }

    private static void AssertNoStore(
        HttpResponseMessage response)
    {
        Assert.True(
            response.Headers.CacheControl?.NoStore == true);

        Assert.Null(response.Headers.Location);
    }

    private static async Task<JsonElement> AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);

        AssertNoStore(response);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            (int)expectedStatus,
            problem.GetProperty("status").GetInt32());

        Assert.Equal(
            expectedCode,
            problem.GetProperty("code").GetString());

        Assert.False(string.IsNullOrWhiteSpace(
            problem.GetProperty("traceId").GetString()));

        Assert.False(string.IsNullOrWhiteSpace(
            problem.GetProperty("title").GetString()));

        return problem;
    }

    private static async Task<WorkspaceResponse>
        AssertCreatedAsync(HttpResponseMessage response)
    {
        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        AssertNoStore(response);

        Assert.Equal(
            "\"rev-1\"",
            response.Headers.ETag?.Tag);

        var json = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        var properties = json.EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[]
            {
                "createdAtUtc",
                "currentUserRole",
                "id",
                "name",
                "timeZone",
                "version"
            },
            properties);

        var workspace = json.Deserialize<WorkspaceResponse>(
            new JsonSerializerOptions(
                JsonSerializerDefaults.Web));

        Assert.NotNull(workspace);

        Assert.NotEqual(Guid.Empty, workspace.Id);

        Assert.Equal("owner", workspace.CurrentUserRole);

        Assert.Equal(1L, workspace.Version);

        Assert.Equal(
            DateTimeKind.Utc,
            workspace.CreatedAtUtc.Kind);

        return workspace;
    }

    private async Task AssertNoWorkspacesAsync()
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        Assert.Equal(0, await db.Workspaces.CountAsync());

        Assert.Equal(
            0,
            await db.WorkspaceMembers.CountAsync());
    }

    // TEST 01–08: Invalid request validation.
    [Theory]
    [InlineData("missing-name", "name")]
    [InlineData("null-name", "name")]
    [InlineData("blank-name", "name")]
    [InlineData("long-name", "name")]
    [InlineData("null-character", "name")]
    [InlineData("invalid-timezone", "timeZone")]
    [InlineData("blank-timezone", "timeZone")]
    [InlineData("long-timezone", "timeZone")]
    public async Task Create_InvalidRequest_Returns400(
        string scenario,
        string expectedField)
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        object payload = scenario switch
        {
            "missing-name" => new { },

            "null-name" => new
            {
                name = (string?)null
            },

            "blank-name" => new
            {
                name = "   "
            },

            "long-name" => new
            {
                name = new string('A', 121)
            },

            "null-character" => new
            {
                name = "Invalid\0Name"
            },

            "invalid-timezone" => new
            {
                name = "Test Workspace",
                timeZone = "Invalid/Zone"
            },

            "blank-timezone" => new
            {
                name = "Test Workspace",
                timeZone = ""
            },

            "long-timezone" => new
            {
                name = "Test Workspace",
                timeZone = new string('A', 65)
            },

            _ => throw new ArgumentOutOfRangeException(
                nameof(scenario))
        };

        using var response = await PostAsync(
            client,
            csrfToken,
            JsonSerializer.Serialize(payload));

        var problem = await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "VALIDATION_FAILED");

        var errors = problem.GetProperty("errors");

        Assert.Contains(
            errors.EnumerateObject(),
            property =>
                string.Equals(
                    property.Name,
                    expectedField,
                    StringComparison.OrdinalIgnoreCase)
                && property.Value.GetArrayLength() > 0);

        await AssertNoWorkspacesAsync();
    }

    // TEST 09: Malformed JSON.
    [Fact]
    public async Task Create_MalformedJson_Returns400()
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        using var response = await PostAsync(
            client,
            csrfToken,
            "{\"name\":");

        var problem = await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "VALIDATION_FAILED");

        Assert.NotEmpty(
            problem.GetProperty("errors")
                .EnumerateObject()
                .ToArray());

        await AssertNoWorkspacesAsync();
    }

    // TEST 10–11: Default timezone.
    [Theory]
    [InlineData("{\"name\":\"Default Workspace\"}")]
    [InlineData(
        "{\"name\":\"Default Workspace\",\"timeZone\":null}")]
    public async Task Create_UsesDefaultTimeZone(
        string json)
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        using var response = await PostAsync(
            client,
            csrfToken,
            json);

        var workspace = await AssertCreatedAsync(response);

        Assert.Equal(
            "Europe/Istanbul",
            workspace.TimeZone);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var stored = await db.Workspaces
            .AsNoTracking()
            .Include(item => item.Members)
            .SingleAsync();

        Assert.Equal(workspace.Id, stored.Id);

        Assert.Equal("Europe/Istanbul", stored.TimeZone);

        Assert.Equal(userId, stored.CreatedByUserId);

        var owner = Assert.Single(stored.Members);

        Assert.Equal(userId, owner.UserId);
        Assert.Equal(WorkspaceRole.Owner, owner.Role);
    }

    // TEST 12: Multiple workspaces.
    [Fact]
    public async Task Create_AllowsMultipleWorkspaces()
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        using var firstResponse = await PostAsync(
            client,
            csrfToken,
            """
            {"name":"First Workspace"}
            """);

        var first = await AssertCreatedAsync(firstResponse);

        csrfToken = await GetCsrfAsync(client);

        using var secondResponse = await PostAsync(
            client,
            csrfToken,
            """
            {"name":"Second Workspace"}
            """);

        var second = await AssertCreatedAsync(secondResponse);

        Assert.NotEqual(first.Id, second.Id);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var workspaces = await db.Workspaces
            .AsNoTracking()
            .Include(item => item.Members)
            .ToListAsync();

        Assert.Equal(2, workspaces.Count);

        Assert.Contains(workspaces, item =>
            item.Id == first.Id &&
            item.Name == "First Workspace");

        Assert.Contains(workspaces, item =>
            item.Id == second.Id &&
            item.Name == "Second Workspace");

        Assert.All(workspaces, workspace =>
        {
            Assert.Equal(userId, workspace.CreatedByUserId);

            var owner = Assert.Single(workspace.Members);

            Assert.Equal(userId, owner.UserId);

            Assert.Equal(WorkspaceRole.Owner, owner.Role);
        });
    }

    // TEST 13: User deleted after login.
    [Fact]
    public async Task Create_DeletedUser_Returns401()
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByIdAsync(
                userId.ToString());

            Assert.NotNull(user);

            var deleted = await manager.DeleteAsync(user);

            Assert.True(deleted.Succeeded);
        }

        using var response = await PostAsync(
            client,
            csrfToken,
            """
            {"name":"Deleted User Workspace"}
            """);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");

        await AssertNoWorkspacesAsync();
    }

    // TEST 14: Request after logout.
    [Fact]
    public async Task Create_AfterLogout_Returns401()
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        using var logout = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/auth/logout");

        logout.Headers.Add(
            "X-CSRF-TOKEN",
            csrfToken);

        using var logoutResponse =
            await client.SendAsync(logout);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logoutResponse.StatusCode);

        using var response = await PostAsync(
            client,
            csrfToken,
            """
            {"name":"After Logout Workspace"}
            """);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");

        await AssertNoWorkspacesAsync();
    }

    // TEST 15: HTTP rollback and recovery.
    [Fact]
    public async Task Create_MembershipFailure_RollsBackAndRecovers()
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            // Test-only constraint.
            await db.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE "WorkspaceMembers"
                ADD CONSTRAINT "CK_Test_ApiRejectMembership"
                CHECK (false);
                """);
        }

        using var failed = await PostAsync(
            client,
            csrfToken,
            """
            {"name":"Rollback Workspace"}
            """);

        var problem = await AssertProblemAsync(
            failed,
            HttpStatusCode.InternalServerError,
            "INTERNAL_ERROR");

        Assert.Equal(
            "An unexpected error occurred.",
            problem.GetProperty("detail").GetString());

        Assert.Equal(
            WorkspaceEndpoint,
            problem.GetProperty("instance").GetString());

        var errorJson = problem.GetRawText();

        Assert.DoesNotContain(
            "CK_Test_ApiRejectMembership",
            errorJson);

        Assert.DoesNotContain(
            "DbUpdateException",
            errorJson);

        Assert.DoesNotContain(
            "PostgresException",
            errorJson);

        await AssertNoWorkspacesAsync();

        // Remove the test-only constraint.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            await db.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE "WorkspaceMembers"
                DROP CONSTRAINT "CK_Test_ApiRejectMembership";
                """);

            Assert.Equal(1, await db.Users.CountAsync());
        }

        // A new HTTP request should succeed.
        csrfToken = await GetCsrfAsync(client);

        using var recovered = await PostAsync(
            client,
            csrfToken,
            """
            {"name":"Recovered Workspace"}
            """);

        var workspace = await AssertCreatedAsync(recovered);

        Assert.Equal(
            "Recovered Workspace",
            workspace.Name);

        using var verificationScope =
            factory.Services.CreateScope();

        var verificationDb = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var stored = await verificationDb.Workspaces
            .AsNoTracking()
            .Include(item => item.Members)
            .SingleAsync();

        Assert.Equal(workspace.Id, stored.Id);

        Assert.Equal(
            "Recovered Workspace",
            stored.Name);

        var owner = Assert.Single(stored.Members);

        Assert.Equal(userId, owner.UserId);
        Assert.Equal(WorkspaceRole.Owner, owner.Role);
    }

    private static async Task AssertWorkspaceStatusAsync(
    HttpClient client,
    bool expected)
    {
        using var response = await client.GetAsync(
            $"{WorkspaceEndpoint}/status");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        AssertNoStore(response);

        var json = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        var property = Assert.Single(
            json.EnumerateObject().ToArray());

        Assert.Equal("hasWorkspace", property.Name);

        Assert.Equal(expected, property.Value.GetBoolean());
    }

    // TEST 01: Anonymous access.

    [Fact]
    public async Task Status_AnonymousUser_Returns401()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(
            $"{WorkspaceEndpoint}/status");

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");

        await AssertNoWorkspacesAsync();
    }

    // TEST 02: Status changes after real creation.

    [Fact]
    public async Task Status_ChangesAfterWorkspaceCreation()
    {
        using var client = CreateClient();

        var csrfToken = await SignInAsync(client);

        await AssertWorkspaceStatusAsync(client, false);

        await AssertNoWorkspacesAsync();

        using var created = await PostAsync(
            client,
            csrfToken,
            """
        {"name":"Onboarding Workspace"}
        """);

        await AssertCreatedAsync(created);

        await AssertWorkspaceStatusAsync(client, true);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        Assert.Equal(1, await db.Workspaces.CountAsync());

        Assert.Equal(
            1,
            await db.WorkspaceMembers.CountAsync());
    }

    // TEST 03–07: Active membership rules.

    [Theory]
    [InlineData("foreign", false)]
    [InlineData("member", true)]
    [InlineData("admin", true)]
    [InlineData("revoked", false)]
    [InlineData("disabled", false)]
    public async Task Status_UsesActiveMembership(
        string scenario,
        bool expected)
    {
        using var client = CreateClient();

        await SignInAsync(client);

        var otherUserId = Guid.NewGuid();

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var createdUser = await manager.CreateAsync(
                new ApplicationUser
                {
                    Id = otherUserId,
                    UserName = otherUserId.ToString("N"),
                    Email = "other-owner@example.test",
                    FullName = "Other Workspace Owner",
                    EmailConfirmed = true
                },
                Password);

            Assert.True(createdUser.Succeeded);

            var service = scope.ServiceProvider
                .GetRequiredService<IWorkspaceService>();

            var result = await service.CreateAsync(
                otherUserId,
                new CreateWorkspaceRequest
                {
                    Name = "Other Workspace"
                });

            Assert.True(result.Succeeded);

            var workspaceId = result.Workspace!.Id;

            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var workspace = await db.Workspaces
                .SingleAsync(item => item.Id == workspaceId);

            var now = DateTime.UtcNow;

            if (scenario != "foreign")
            {
                db.WorkspaceMembers.Add(
                    new WorkspaceMember
                    {
                        WorkspaceId = workspaceId,
                        UserId = userId,
                        Role = scenario == "admin"
                            ? WorkspaceRole.Admin
                            : WorkspaceRole.Member,
                        JoinedAtUtc = now,
                        RevokedAtUtc = scenario == "revoked"
                            ? now
                            : null,
                        Workspace = workspace
                    });
            }

            if (scenario == "disabled")
            {
                workspace.DisabledAtUtc = now;
            }

            await db.SaveChangesAsync();
        }

        await AssertWorkspaceStatusAsync(
            client,
            expected);
    }

    // TEST 08: Deleted account.

    [Fact]
    public async Task Status_DeletedUser_Returns401()
    {
        using var client = CreateClient();

        await SignInAsync(client);

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByIdAsync(
                userId.ToString());

            Assert.NotNull(user);

            var result = await manager.DeleteAsync(user);

            Assert.True(result.Succeeded);
        }

        using var response = await client.GetAsync(
            $"{WorkspaceEndpoint}/status");

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");
    }
}