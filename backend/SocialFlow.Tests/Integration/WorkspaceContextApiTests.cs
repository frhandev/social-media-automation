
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

namespace SocialFlow.Tests.Integration;

public sealed partial class WorkspaceContextApiTests : IAsyncLifetime
{
    private const string Endpoint =
        "/api/v1/workspaces/context";

    private const string VersionHeader =
        "X-Workspace-Context-Version";

    private const string Password =
        "ExamplePass123!";

    private const string Email =
        "owner@example.com";

    private const string OtherEmail =
        "other@example.com";

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

    private SocialFlowApiFactory factory = null!;

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();

        factory = new SocialFlowApiFactory(
            postgres.GetConnectionString());

        using var scope =
            factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var manager = scope.ServiceProvider
            .GetRequiredService<
                UserManager<ApplicationUser>>();

        foreach (var email in new[] { Email, OtherEmail })
        {
            var id = Guid.NewGuid();

            var result = await manager.CreateAsync(
                new ApplicationUser
                {
                    Id = id,
                    UserName = id.ToString("N"),
                    Email = email,
                    FullName = "Test User",
                    EmailConfirmed = false
                },
                Password);

            Assert.True(result.Succeeded);
        }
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

    private static async Task RefreshCsrfAsync(
        HttpClient client)
    {
        client.DefaultRequestHeaders.Remove(
            "X-CSRF-TOKEN");

        var csrf = await client
            .GetFromJsonAsync<CsrfResponse>(
                "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN",
            csrf.CsrfToken);
    }

    private async Task<HttpClient> SignInAsync(
        string email = Email)
    {
        var client = CreateClient();

        await RefreshCsrfAsync(client);

        using var response =
            await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new
                {
                    email,
                    password = Password
                });

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        await RefreshCsrfAsync(client);

        return client;
    }

    private static async Task<Guid> CreateWorkspaceAsync(
        HttpClient client,
        string name)
    {
        using var response =
            await client.PostAsJsonAsync(
                "/api/v1/workspaces",
                new
                {
                    name,
                    timeZone = "Europe/Istanbul"
                });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var body = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        return body.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage>
        SelectAsync(
            HttpClient client,
            Guid workspaceId,
            string? version)
    {
        using var request =
            new HttpRequestMessage(
                HttpMethod.Put,
                Endpoint);

        request.Content = JsonContent.Create(
            new { workspaceId });

        if (version is not null)
        {
            request.Headers.TryAddWithoutValidation(
                VersionHeader,
                version);
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage>
        ClearAsync(
            HttpClient client,
            string? version)
    {
        using var request =
            new HttpRequestMessage(
                HttpMethod.Delete,
                Endpoint);

        if (version is not null)
        {
            request.Headers.TryAddWithoutValidation(
                VersionHeader,
                version);
        }

        return await client.SendAsync(request);
    }

    private static async Task AssertContextAsync(
        HttpResponseMessage response,
        long expectedVersion,
        Guid? expectedWorkspaceId)
    {
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.True(
            response.Headers.CacheControl?.NoStore);

        var body = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            expectedVersion,
            body.GetProperty("contextVersion")
                .GetInt64());

        var workspace =
            body.GetProperty("activeWorkspace");

        if (expectedWorkspaceId is null)
        {
            Assert.Equal(
                JsonValueKind.Null,
                workspace.ValueKind);

            return;
        }

        Assert.Equal(
            expectedWorkspaceId.Value,
            workspace.GetProperty("id").GetGuid());

        Assert.Equal(
            "owner",
            workspace.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Context_AnonymousRequests_AreRejected()
    {
        using var client = CreateClient();

        using var get =
            await client.GetAsync(Endpoint);

        using var put =
            await SelectAsync(
                client,
                Guid.NewGuid(),
                "0");

        using var delete =
            await ClearAsync(client, "0");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            get.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            put.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            delete.StatusCode);

        Assert.Null(get.Headers.Location);
        Assert.Null(put.Headers.Location);
        Assert.Null(delete.Headers.Location);
    }

    [Fact]
    public async Task Context_NewSession_StartsEmpty()
    {
        using var client = await SignInAsync();

        using var response =
            await client.GetAsync(Endpoint);

        await AssertContextAsync(
            response,
            0,
            null);
    }

    [Fact]
    public async Task Context_SelectSwitchClear_PersistsState()
    {
        using var client = await SignInAsync();

        var first = await CreateWorkspaceAsync(
            client,
            "First Workspace");

        var second = await CreateWorkspaceAsync(
            client,
            "Second Workspace");

        using var select =
            await SelectAsync(client, first, "0");

        await AssertContextAsync(select, 1, first);

        using var read =
            await client.GetAsync(Endpoint);

        await AssertContextAsync(read, 1, first);

        using var repeated =
            await SelectAsync(client, first, "1");

        await AssertContextAsync(repeated, 1, first);

        using var switched =
            await SelectAsync(client, second, "1");

        await AssertContextAsync(switched, 2, second);

        using var cleared =
            await ClearAsync(client, "2");

        await AssertContextAsync(cleared, 3, null);

        using var repeatedClear =
            await ClearAsync(client, "3");

        await AssertContextAsync(
            repeatedClear, 3, null);

        using var finalRead =
            await client.GetAsync(Endpoint);

        await AssertContextAsync(
            finalRead, 3, null);
    }

    [Fact]
    public async Task Context_StaleVersion_ReturnsConflict()
    {
        using var client = await SignInAsync();

        var workspace = await CreateWorkspaceAsync(
            client,
            "Versioned Workspace");

        using var selected =
            await SelectAsync(client, workspace, "0");

        await AssertContextAsync(
            selected, 1, workspace);

        using var staleSelect =
            await SelectAsync(client, workspace, "0");

        using var staleClear =
            await ClearAsync(client, "0");

        Assert.Equal(
            HttpStatusCode.Conflict,
            staleSelect.StatusCode);

        Assert.Equal(
            HttpStatusCode.Conflict,
            staleClear.StatusCode);

        using var current =
            await client.GetAsync(Endpoint);

        await AssertContextAsync(
            current, 1, workspace);
    }

    [Fact]
    public async Task Context_MissingVersion_Returns428()
    {
        using var client = await SignInAsync();

        using var put =
            await SelectAsync(
                client,
                Guid.NewGuid(),
                null);

        using var delete =
            await ClearAsync(client, null);

        Assert.Equal(
            (HttpStatusCode)428,
            put.StatusCode);

        Assert.Equal(
            (HttpStatusCode)428,
            delete.StatusCode);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("1,2")]
    [InlineData("9007199254740992")]
    public async Task Context_InvalidVersion_Returns400(
        string version)
    {
        using var client = await SignInAsync();

        using var put =
            await SelectAsync(
                client,
                Guid.NewGuid(),
                version);

        using var delete =
            await ClearAsync(client, version);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            put.StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            delete.StatusCode);
    }

    [Fact]
    public async Task Context_InvalidBody_Returns400()
    {
        using var client = await SignInAsync();

        var bodies = new object[]
        {
            new { },
            new { workspaceId = Guid.Empty },
            new { workspaceId = "invalid-uuid" },
            new
            {
                workspaceId = Guid.NewGuid(),
                userId = Guid.NewGuid()
            }
        };

        foreach (var body in bodies)
        {
            using var request =
                new HttpRequestMessage(
                    HttpMethod.Put,
                    Endpoint);

            request.Headers.Add(
                VersionHeader,
                "0");

            request.Content =
                JsonContent.Create(body);

            using var response =
                await client.SendAsync(request);

            Assert.Equal(
                HttpStatusCode.BadRequest,
                response.StatusCode);
        }
    }

    [Fact]
    public async Task Context_WithoutCsrf_Returns400()
    {
        using var client = await SignInAsync();

        var workspace = await CreateWorkspaceAsync(
            client,
            "Protected Workspace");

        client.DefaultRequestHeaders.Remove(
            "X-CSRF-TOKEN");

        using var put =
            await SelectAsync(
                client, workspace, "0");

        using var delete =
            await ClearAsync(client, "0");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            put.StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            delete.StatusCode);

        using var current =
            await client.GetAsync(Endpoint);

        await AssertContextAsync(
            current, 0, null);
    }


    [Fact]
    public async Task Context_ForeignWorkspace_Returns404()
    {
        using var owner = await SignInAsync();

        using var other =
            await SignInAsync(OtherEmail);

        var foreignWorkspace = await CreateWorkspaceAsync(
            owner,
            "Private Workspace");

        var ownWorkspace = await CreateWorkspaceAsync(
            other,
            "Authorized Workspace");

        // Establish an authorized active workspace.

        using var selected = await SelectAsync(
            other,
            ownWorkspace,
            "0");

        await AssertContextAsync(
            selected,
            1,
            ownWorkspace);

        // Attempt to select another user's workspace.

        using var forbidden = await SelectAsync(
            other,
            foreignWorkspace,
            "1");

        using var unknown = await SelectAsync(
            other,
            Guid.NewGuid(),
            "1");

        Assert.Equal(
            HttpStatusCode.NotFound,
            forbidden.StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            unknown.StatusCode);

        // Rejected requests must not modify the context.

        using var current =
            await other.GetAsync(Endpoint);

        await AssertContextAsync(
            current,
            1,
            ownWorkspace);

        // The foreign owner's session remains unchanged.

        using var ownerContext =
            await owner.GetAsync(Endpoint);

        await AssertContextAsync(
            ownerContext,
            0,
            null);
    }

    [Fact]
    public async Task Context_IndependentSessions_AreIsolated()
    {
        using var first = await SignInAsync();

        using var second = await SignInAsync();

        var workspace = await CreateWorkspaceAsync(
            first,
            "Session Workspace");

        using var selected =
            await SelectAsync(
                first, workspace, "0");

        await AssertContextAsync(
            selected, 1, workspace);

        using var otherContext =
            await second.GetAsync(Endpoint);

        await AssertContextAsync(
            otherContext, 0, null);
    }
}
