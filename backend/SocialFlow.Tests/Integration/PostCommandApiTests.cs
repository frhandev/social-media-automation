using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Posts.Contracts;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class PostCommandApiTests
{
    private const string Password = "ExamplePass123!";
    private const string PostsPath = "/api/v1/posts";

    [Fact]
    public async Task CreateDraft_EnforcesSecurityAndPersistsContent()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_posts_command_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

        await postgres.StartAsync();

        using var factory = new SocialFlowApiFactory(postgres.GetConnectionString());

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();

        await CreateUser(manager, ownerId, "command-owner@example.test");

        await CreateUser(manager, memberId, "command-member@example.test");

        HttpClient NewClient() =>
            factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    HandleCookies = true,
                    AllowAutoRedirect = false,
                }
            );

        using var anonymous = NewClient();
        using var owner = NewClient();
        using var member = NewClient();

        await Login(owner, "command-owner@example.test");

        var workspaceA = await CreateWorkspace(owner, "Command Workspace A");

        var workspaceB = await CreateWorkspace(owner, "Command Workspace B");

        await SelectWorkspace(owner, workspaceA);

        var validRequest = new
        {
            title = "  Draft integration test  ",
            description = "  Test description  ",
            mediaAssetId = (Guid?)null,
            platformContents = new[]
            {
                new
                {
                    platform = "youtube",
                    title = "Video title",
                    body = "  Video description  ",
                    tags = new[] { " #SocialFlow ", "Testing" },
                    callToAction = "Learn more",
                },
            },
        };

        // 01 — Anonymous access.

        await AssertCreateStatus(anonymous, workspaceA, validRequest, HttpStatusCode.Unauthorized);

        // 02 — Missing workspace header.

        await AssertCreateStatus(owner, null, validRequest, HttpStatusCode.BadRequest);

        // 03 — Mismatched active workspace.

        await AssertCreateStatus(owner, workspaceB, validRequest, HttpStatusCode.NotFound);

        // 04 — Missing CSRF token.

        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        await AssertCreateStatus(owner, workspaceA, validRequest, HttpStatusCode.BadRequest);

        await RefreshCsrf(owner);

        // 05 — Invalid title.

        await AssertCreateStatus(
            owner,
            workspaceA,
            new { title = " ", platformContents = Array.Empty<object>() },
            HttpStatusCode.BadRequest
        );

        // 06 — Invalid platform.

        await AssertCreateStatus(
            owner,
            workspaceA,
            new
            {
                title = "Invalid platform",
                platformContents = new[]
                {
                    new
                    {
                        platform = "facebook",
                        body = "",
                        tags = Array.Empty<string>(),
                    },
                },
            },
            HttpStatusCode.BadRequest
        );

        // 07 — Duplicate platforms.

        await AssertCreateStatus(
            owner,
            workspaceA,
            new
            {
                title = "Duplicate platforms",
                platformContents = new[]
                {
                    validRequest.platformContents[0],
                    validRequest.platformContents[0],
                },
            },
            HttpStatusCode.BadRequest
        );

        // 08 — Duplicate normalized tags.

        await AssertCreateStatus(
            owner,
            workspaceA,
            new
            {
                title = "Duplicate tags",
                platformContents = new[]
                {
                    new
                    {
                        platform = "youtube",
                        body = "",
                        tags = new[] { "AI", "#ai" },
                    },
                },
            },
            HttpStatusCode.BadRequest
        );

        // 09 — Missing media asset.

        await AssertCreateStatus(
            owner,
            workspaceA,
            new
            {
                title = "Missing media",
                mediaAssetId = Guid.NewGuid(),
                platformContents = Array.Empty<object>(),
            },
            HttpStatusCode.NotFound
        );

        // 10 — Successful creation.

        SetWorkspace(owner, workspaceA);

        Guid postId;

        using (var response = await owner.PostAsJsonAsync(PostsPath, validRequest))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            Assert.True(response.Headers.CacheControl?.NoStore);

            Assert.NotNull(response.Headers.Location);

            var post = await response.Content.ReadFromJsonAsync<PostDetailsResponse>();

            Assert.NotNull(post);

            postId = post.Id;

            Assert.NotEqual(Guid.Empty, post.Id);
            Assert.Equal(workspaceA, post.WorkspaceId);
            Assert.Equal(ownerId, post.CreatedByUserId);
            Assert.Equal("Draft integration test", post.Title);
            Assert.Equal("Test description", post.Description);
            Assert.Equal("draft", post.WorkflowStatus);
            Assert.Equal(1L, post.Version);
            Assert.Null(post.MediaAssetId);

            Assert.EndsWith($"/posts/{post.Id}", response.Headers.Location.ToString());

            var content = Assert.Single(post.PlatformContents);

            Assert.Equal("youtube", content.Platform);
            Assert.Equal("Video description", content.Body);

            Assert.Equal(new[] { "SocialFlow", "Testing" }, content.Tags.ToArray());
        }

        // 11 — Persistence.

        var persisted = await db
            .Posts.AsNoTracking()
            .Include(post => post.PlatformContents)
            .SingleAsync(post => post.Id == postId);

        Assert.Equal(workspaceA, persisted.WorkspaceId);
        Assert.Equal(ownerId, persisted.CreatedByUserId);
        Assert.Equal(1L, persisted.Version);

        Assert.Single(persisted.PlatformContents);

        // 12 — Minimal draft.

        using (
            var response = await owner.PostAsJsonAsync(
                PostsPath,
                new { title = "Minimal draft", platformContents = Array.Empty<object>() }
            )
        )
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            var post = await response.Content.ReadFromJsonAsync<PostDetailsResponse>();

            Assert.NotNull(post);
            Assert.Null(post.MediaAssetId);
            Assert.Null(post.Description);
            Assert.Empty(post.PlatformContents);
        }

        // 13 — Member cannot create.

        db.WorkspaceMembers.Add(
            new WorkspaceMember
            {
                WorkspaceId = workspaceA,
                UserId = memberId,
                Role = WorkspaceRole.Member,
                JoinedAtUtc = DateTime.UtcNow,
            }
        );

        await db.SaveChangesAsync();

        await Login(member, "command-member@example.test");

        await SelectWorkspace(member, workspaceA);

        await AssertCreateStatus(member, workspaceA, validRequest, HttpStatusCode.Forbidden);

        // 14 — Admin cannot create.

        await db
            .WorkspaceMembers.Where(item =>
                item.WorkspaceId == workspaceA && item.UserId == memberId
            )
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(item => item.Role, WorkspaceRole.Admin)
            );

        await AssertCreateStatus(member, workspaceA, validRequest, HttpStatusCode.Forbidden);

        // 15 — Tenant isolation.

        await SelectWorkspace(owner, workspaceB);

        SetWorkspace(owner, workspaceB);

        using (var response = await owner.GetAsync($"{PostsPath}/{postId}"))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // 16 — Rejected requests did not create posts.

        Assert.Equal(2, await db.Posts.AsNoTracking().CountAsync());

        Assert.Equal(1, await db.PostPlatformContents.AsNoTracking().CountAsync());
    }

    private static async Task CreateUser(
        UserManager<ApplicationUser> manager,
        Guid id,
        string email
    )
    {
        var result = await manager.CreateAsync(
            new ApplicationUser
            {
                Id = id,
                UserName = id.ToString("N"),
                Email = email,
                FullName = "Post Command Test User",
            },
            Password
        );

        Assert.True(result.Succeeded);
    }

    private static async Task RefreshCsrf(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.CsrfToken);
    }

    private static async Task Login(HttpClient client, string email)
    {
        await RefreshCsrf(client);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = Password }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await RefreshCsrf(client);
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

    private static async Task AssertCreateStatus(
        HttpClient client,
        Guid? workspaceId,
        object body,
        HttpStatusCode expected
    )
    {
        client.DefaultRequestHeaders.Remove("X-Workspace-Id");

        using var request = new HttpRequestMessage(HttpMethod.Post, PostsPath);

        if (workspaceId.HasValue)
        {
            request.Headers.Add("X-Workspace-Id", workspaceId.Value.ToString());
        }

        request.Content = JsonContent.Create(body);

        using var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }
}
