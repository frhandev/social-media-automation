using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Posts.Contracts;
using SocialFlow.Domain.Posts;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class PostMutationApiTests
{
    private const string Password = "ExamplePass123!";
    private const string PostsPath = "/api/v1/posts";

    [Fact]
    public async Task UpdateAndDelete_EnforceSecurityAndConcurrency()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_post_mutations_test")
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

        await CreateUser(manager, ownerId, "mutation-owner@example.test");

        await CreateUser(manager, memberId, "mutation-member@example.test");

        HttpClient NewClient() =>
            factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    HandleCookies = true,
                    AllowAutoRedirect = false,
                }
            );

        using var owner = NewClient();
        using var member = NewClient();
        using var anonymous = NewClient();

        await Login(owner, "mutation-owner@example.test");

        var workspaceA = await CreateWorkspace(owner, "Mutation Workspace A");

        var workspaceB = await CreateWorkspace(owner, "Mutation Workspace B");

        await SelectWorkspace(owner, workspaceA);

        SetWorkspace(owner, workspaceA);

        var original = await CreateDraft(owner);

        var postId = original.Id;

        var endpoint = $"{PostsPath}/{postId}";

        var update = new
        {
            title = "Updated draft",
            description = "Updated description",
            mediaAssetId = (Guid?)null,
            version = 1L,
            platformContents = new[]
            {
                new
                {
                    platform = "instagram",
                    title = (string?)null,
                    body = "Updated caption",
                    tags = new[] { "AI, Security", "Testing" },
                    callToAction = "Learn more",
                },
            },
        };

        // 01 — Anonymous access.

        SetWorkspace(anonymous, workspaceA);

        await AssertStatus(
            anonymous,
            HttpMethod.Put,
            endpoint,
            HttpStatusCode.Unauthorized,
            update
        );

        await AssertStatus(
            anonymous,
            HttpMethod.Delete,
            $"{endpoint}?version=1",
            HttpStatusCode.Unauthorized
        );

        // 02 — Missing CSRF.

        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        await AssertStatus(owner, HttpMethod.Put, endpoint, HttpStatusCode.BadRequest, update);

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=1",
            HttpStatusCode.BadRequest
        );

        await RefreshCsrf(owner);

        // 03 — Missing workspace header.

        owner.DefaultRequestHeaders.Remove("X-Workspace-Id");

        await AssertStatus(owner, HttpMethod.Put, endpoint, HttpStatusCode.BadRequest, update);

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=1",
            HttpStatusCode.BadRequest
        );

        SetWorkspace(owner, workspaceA);

        // 04 — Invalid versions.

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=0",
            HttpStatusCode.BadRequest
        );

        await AssertStatus(owner, HttpMethod.Delete, endpoint, HttpStatusCode.BadRequest);

        // 05 — Member authorization.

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

        await Login(member, "mutation-member@example.test");

        await SelectWorkspace(member, workspaceA);

        SetWorkspace(member, workspaceA);

        await AssertStatus(member, HttpMethod.Put, endpoint, HttpStatusCode.Forbidden, update);

        await AssertStatus(
            member,
            HttpMethod.Delete,
            $"{endpoint}?version=1",
            HttpStatusCode.Forbidden
        );

        // 06 — Admin authorization.

        await db
            .WorkspaceMembers.Where(item =>
                item.WorkspaceId == workspaceA && item.UserId == memberId
            )
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(item => item.Role, WorkspaceRole.Admin)
            );

        await AssertStatus(member, HttpMethod.Put, endpoint, HttpStatusCode.Forbidden, update);

        await AssertStatus(
            member,
            HttpMethod.Delete,
            $"{endpoint}?version=1",
            HttpStatusCode.Forbidden
        );

        // 07 — Cross-workspace IDOR.

        await SelectWorkspace(owner, workspaceB);

        SetWorkspace(owner, workspaceB);

        await AssertStatus(owner, HttpMethod.Put, endpoint, HttpStatusCode.NotFound, update);

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=1",
            HttpStatusCode.NotFound
        );

        await SelectWorkspace(owner, workspaceA);

        SetWorkspace(owner, workspaceA);

        // 08 — Rejected requests changed nothing.

        var unchanged = await db.Posts.AsNoTracking().SingleAsync(post => post.Id == postId);

        Assert.Equal(original.Title, unchanged.Title);
        Assert.Equal(1L, unchanged.Version);

        // 09 — Successful update.

        using (var response = await owner.PutAsJsonAsync(endpoint, update))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            Assert.True(response.Headers.CacheControl?.NoStore);

            var updated = await response.Content.ReadFromJsonAsync<PostDetailsResponse>();

            Assert.NotNull(updated);

            Assert.Equal(postId, updated.Id);
            Assert.Equal(workspaceA, updated.WorkspaceId);
            Assert.Equal(ownerId, updated.CreatedByUserId);
            Assert.Equal(unchanged.CreatedAtUtc, updated.CreatedAtUtc);
            Assert.Equal("Updated draft", updated.Title);
            Assert.Equal("draft", updated.WorkflowStatus);
            Assert.Equal(2L, updated.Version);

            var content = Assert.Single(updated.PlatformContents);

            Assert.Equal("instagram", content.Platform);

            Assert.Equal(new[] { "AI, Security", "Testing" }, content.Tags.ToArray());
        }

        // 10 — Platform content replacement.

        var persisted = await db
            .Posts.AsNoTracking()
            .Include(post => post.PlatformContents)
            .SingleAsync(post => post.Id == postId);

        Assert.Equal(2L, persisted.Version);

        var persistedContent = Assert.Single(persisted.PlatformContents);

        Assert.Equal(PostPlatform.Instagram, persistedContent.Platform);

        Assert.Equal("Updated caption", persistedContent.Body);

        // 11 — Stale update and stale deletion.

        await AssertStatus(owner, HttpMethod.Put, endpoint, HttpStatusCode.Conflict, update);

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=1",
            HttpStatusCode.Conflict
        );

        var afterConflict = await db.Posts.AsNoTracking().SingleAsync(post => post.Id == postId);

        Assert.Equal(2L, afterConflict.Version);
        Assert.Equal("Updated draft", afterConflict.Title);

        // 12 — Ready posts cannot be mutated.

        await db
            .Posts.Where(post => post.Id == postId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(post => post.WorkflowStatus, PostWorkflowStatus.Ready)
            );

        await AssertStatus(
            owner,
            HttpMethod.Put,
            endpoint,
            HttpStatusCode.Conflict,
            new
            {
                update.title,
                update.description,
                update.mediaAssetId,
                update.platformContents,
                version = 2L,
            }
        );

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=2",
            HttpStatusCode.Conflict
        );

        // Restore test fixture to draft.

        await db
            .Posts.Where(post => post.Id == postId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(post => post.WorkflowStatus, PostWorkflowStatus.Draft)
            );

        // 13 — Successful deletion.

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=2",
            HttpStatusCode.NoContent
        );

        // 14 — Database persistence and cascade.

        Assert.False(await db.Posts.AsNoTracking().AnyAsync(post => post.Id == postId));

        Assert.False(
            await db
                .PostPlatformContents.AsNoTracking()
                .AnyAsync(content => content.PostId == postId)
        );

        // 15 — Deleted resource is unavailable.

        await AssertStatus(owner, HttpMethod.Get, endpoint, HttpStatusCode.NotFound);

        await AssertStatus(
            owner,
            HttpMethod.Delete,
            $"{endpoint}?version=2",
            HttpStatusCode.NotFound
        );
    }

    private static async Task<PostDetailsResponse> CreateDraft(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            PostsPath,
            new
            {
                title = "Original draft",
                platformContents = new[]
                {
                    new
                    {
                        platform = "youtube",
                        body = "Original content",
                        tags = new[] { "Original" },
                    },
                },
            }
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var post = await response.Content.ReadFromJsonAsync<PostDetailsResponse>();

        Assert.NotNull(post);

        return post;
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
                FullName = "Post Mutation Test User",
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

    private static async Task AssertStatus(
        HttpClient client,
        HttpMethod method,
        string endpoint,
        HttpStatusCode expected,
        object? body = null
    )
    {
        using var request = new HttpRequestMessage(method, endpoint);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }
}
