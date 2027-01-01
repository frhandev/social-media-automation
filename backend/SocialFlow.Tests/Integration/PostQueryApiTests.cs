using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Posts.Contracts;
using SocialFlow.Domain.Posts;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class PostQueryApiTests
{
    private const string Password = "ExamplePass123!";
    private const string PostsPath = "/api/v1/posts";

    [Fact]
    public async Task ReadPosts_EnforcesWorkspaceSecurityAndFilters()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_posts_query_test")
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

        await CreateUser(manager, ownerId, "posts-owner@example.test");

        await CreateUser(manager, memberId, "posts-member@example.test");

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

        await Login(owner, "posts-owner@example.test");

        var workspaceA = await CreateWorkspace(owner, "Posts Workspace A");

        var workspaceB = await CreateWorkspace(owner, "Posts Workspace B");

        await SelectWorkspace(owner, workspaceA);

        var now = DateTime.UtcNow;

        var draft = CreatePost(
            workspaceA,
            ownerId,
            "Launch campaign",
            PostWorkflowStatus.Draft,
            PostPlatform.YouTube,
            now
        );

        var ready = CreatePost(
            workspaceA,
            ownerId,
            "Product announcement",
            PostWorkflowStatus.Ready,
            PostPlatform.Instagram,
            now.AddMinutes(-1)
        );

        var other = CreatePost(
            workspaceB,
            ownerId,
            "Private workspace post",
            PostWorkflowStatus.Draft,
            PostPlatform.TikTok,
            now
        );

        db.Posts.AddRange(draft, ready, other);

        db.WorkspaceMembers.Add(
            new WorkspaceMember
            {
                WorkspaceId = workspaceA,
                UserId = memberId,
                Role = WorkspaceRole.Member,
                JoinedAtUtc = now,
            }
        );

        await db.SaveChangesAsync();

        // 01 — Anonymous requests.

        await AssertStatus(anonymous, PostsPath, workspaceA, HttpStatusCode.Unauthorized);

        await AssertStatus(
            anonymous,
            $"{PostsPath}/{draft.Id}",
            workspaceA,
            HttpStatusCode.Unauthorized
        );

        // 02 — Missing workspace header.

        await AssertStatus(owner, PostsPath, null, HttpStatusCode.BadRequest);

        // 03 — Invalid workspace context.

        await AssertStatus(owner, PostsPath, workspaceB, HttpStatusCode.NotFound);

        SetWorkspace(owner, workspaceA);

        // GET requests do not require a CSRF token.

        owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        // 04 — Listing and tenant isolation.

        var list = await ReadList(owner);

        Assert.Equal(2, list.TotalItems);
        Assert.Equal(2, list.Items.Count());

        Assert.Contains(list.Items, post => post.Id == draft.Id);

        Assert.Contains(list.Items, post => post.Id == ready.Id);

        Assert.DoesNotContain(list.Items, post => post.Id == other.Id);

        // 05 — Stable pagination and sorting.

        var page1 = await ReadList(owner, "?page=1&pageSize=1");

        var page2 = await ReadList(owner, "?page=2&pageSize=1");

        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page2.TotalPages);

        Assert.Equal(draft.Id, Assert.Single(page1.Items).Id);

        Assert.Equal(ready.Id, Assert.Single(page2.Items).Id);

        // 06 — Status and platform filters.

        var drafts = await ReadList(owner, "?status=draft");

        Assert.Equal(draft.Id, Assert.Single(drafts.Items).Id);

        var instagram = await ReadList(owner, "?platform=instagram&status=ready");

        Assert.Equal(ready.Id, Assert.Single(instagram.Items).Id);

        // 07 — Case-insensitive search.

        var search = await ReadList(owner, "?search=LAUNCH");

        Assert.Equal(draft.Id, Assert.Single(search.Items).Id);

        var descriptionSearch = await ReadList(owner, "?search=integration");

        Assert.Equal(2, descriptionSearch.TotalItems);

        // 08 — Literal wildcard search.

        var wildcard = await ReadList(owner, "?search=%25");

        Assert.Empty(wildcard.Items);

        // 09 — Invalid query parameters.

        foreach (
            var query in new[]
            {
                "?page=0",
                "?pageSize=101",
                "?status=published",
                "?platform=facebook",
                "?page=2147483647&pageSize=100",
            }
        )
        {
            await AssertStatus(owner, PostsPath + query, workspaceA, HttpStatusCode.BadRequest);
        }

        // 10 — Post details.

        using (var response = await owner.GetAsync($"{PostsPath}/{draft.Id}"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            Assert.True(response.Headers.CacheControl?.NoStore);

            var details = await response.Content.ReadFromJsonAsync<PostDetailsResponse>();

            Assert.NotNull(details);

            Assert.Equal(draft.Id, details.Id);

            Assert.Equal(workspaceA, details.WorkspaceId);

            Assert.Equal(ownerId, details.CreatedByUserId);

            Assert.Equal("draft", details.WorkflowStatus);

            Assert.Equal(1L, details.Version);

            var content = Assert.Single(details.PlatformContents);

            Assert.Equal("youtube", content.Platform);

            Assert.Equal("Integration test content.", content.Body);

            Assert.Contains("Testing", content.Tags);

            Assert.Equal("Learn more", content.CallToAction);
        }

        // 11 — Missing and cross-workspace posts.

        await AssertStatus(
            owner,
            $"{PostsPath}/{Guid.NewGuid()}",
            workspaceA,
            HttpStatusCode.NotFound
        );

        await AssertStatus(owner, $"{PostsPath}/{other.Id}", workspaceA, HttpStatusCode.NotFound);

        // 12 — Members can read.

        await Login(member, "posts-member@example.test");

        await SelectWorkspace(member, workspaceA);

        SetWorkspace(member, workspaceA);

        var memberList = await ReadList(member);

        Assert.Equal(2, memberList.TotalItems);

        await AssertStatus(member, $"{PostsPath}/{draft.Id}", workspaceA, HttpStatusCode.OK);

        // 13 — Admins can read.

        await db
            .WorkspaceMembers.Where(item =>
                item.WorkspaceId == workspaceA && item.UserId == memberId
            )
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(item => item.Role, WorkspaceRole.Admin)
            );

        await AssertStatus(member, PostsPath, workspaceA, HttpStatusCode.OK);

        // 14 — Workspace switching.

        await RefreshCsrf(owner);

        await SelectWorkspace(owner, workspaceB);

        SetWorkspace(owner, workspaceB);

        var switched = await ReadList(owner);

        Assert.Equal(other.Id, Assert.Single(switched.Items).Id);

        await AssertStatus(owner, $"{PostsPath}/{draft.Id}", workspaceB, HttpStatusCode.NotFound);

        await AssertStatus(owner, PostsPath, workspaceA, HttpStatusCode.NotFound);
    }

    private static Post CreatePost(
        Guid workspaceId,
        Guid userId,
        string title,
        PostWorkflowStatus status,
        PostPlatform platform,
        DateTime now
    )
    {
        var postId = Guid.NewGuid();

        return new Post
        {
            Id = postId,
            WorkspaceId = workspaceId,
            CreatedByUserId = userId,
            Title = title,
            Description = "Integration test description.",
            WorkflowStatus = status,
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            PlatformContents =
            [
                new PostPlatformContent
                {
                    Id = Guid.NewGuid(),
                    WorkspaceId = workspaceId,
                    PostId = postId,
                    Platform = platform,
                    Title = title,
                    Body = "Integration test content.",
                    Tags = ["Testing"],
                    CallToAction = "Learn more",
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                },
            ],
        };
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
                FullName = "Posts Test User",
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
        string path,
        Guid? workspaceId,
        HttpStatusCode expected
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (workspaceId.HasValue)
        {
            request.Headers.Add("X-Workspace-Id", workspaceId.Value.ToString());
        }

        using var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    private static async Task<PagedResponse<PostListItemResponse>> ReadList(
        HttpClient client,
        string query = ""
    )
    {
        using var response = await client.GetAsync(PostsPath + query);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.True(response.Headers.CacheControl?.NoStore);

        var result = await response.Content.ReadFromJsonAsync<
            PagedResponse<PostListItemResponse>
        >();

        Assert.NotNull(result);

        return result;
    }
}
