using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class WorkspaceListingApiTests : IAsyncLifetime
{
    private const string Endpoint =
        "/api/v1/workspaces";

    private const string CurrentEmail =
        "current@example.test";

    private const string OtherEmail =
        "other@example.test";

    private const string EmptyEmail =
        "empty@example.test";

    private const string Password =
        "ExamplePass123!";

    private readonly Guid userId = Guid.NewGuid();

    private readonly Guid otherUserId = Guid.NewGuid();

    private readonly Guid emptyUserId = Guid.NewGuid();

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_listing_api_test")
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
            .GetRequiredService<UserManager<ApplicationUser>>();

        await CreateUserAsync(
            manager,
            userId,
            CurrentEmail);

        await CreateUserAsync(
            manager,
            otherUserId,
            OtherEmail);

        await CreateUserAsync(
            manager,
            emptyUserId,
            EmptyEmail);

        AddWorkspace(
            db, 1, 14, userId, false,
            CreateMembership(
                userId,
                WorkspaceRole.Owner));

        AddWorkspace(
            db, 2, 16, otherUserId, false,
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner),
            CreateMembership(
                userId,
                WorkspaceRole.Admin));

        AddWorkspace(
            db, 3, 16, otherUserId, false,
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner),
            CreateMembership(
                userId,
                WorkspaceRole.Member));

        // Private workspace.
        AddWorkspace(
            db, 4, 16, otherUserId, false,
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner));

        // Revoked membership.
        AddWorkspace(
            db, 5, 16, otherUserId, false,
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner),
            CreateMembership(
                userId,
                WorkspaceRole.Member,
                revoked: true));

        // Disabled workspace.
        AddWorkspace(
            db, 6, 16, userId, true,
            CreateMembership(
                userId,
                WorkspaceRole.Owner));

        await db.SaveChangesAsync();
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
                FullName = "Workspace Listing Test User",
                EmailConfirmed = true
            },
            Password);

        Assert.True(result.Succeeded);
    }

    private static Guid WorkspaceId(int number)
    {
        return Guid.Parse(
            $"10000000-0000-0000-0000-{number:D12}");
    }

    private static WorkspaceMember CreateMembership(
        Guid userId,
        WorkspaceRole role,
        bool revoked = false)
    {
        return new WorkspaceMember
        {
            UserId = userId,
            Role = role,
            RevokedAtUtc = revoked
                ? new DateTime(
                    2026, 12, 16, 10, 0, 0,
                    DateTimeKind.Utc)
                : null
        };
    }

    private static void AddWorkspace(
        ApplicationDbContext db,
        int number,
        int day,
        Guid creatorId,
        bool disabled,
        params WorkspaceMember[] memberships)
    {
        var createdAt = new DateTime(
            2026, 12, day, 9, 0, 0,
            DateTimeKind.Utc);

        var workspace = new Workspace
        {
            Id = WorkspaceId(number),
            CreatedByUserId = creatorId,
            Name = $"Workspace {number}",
            TimeZone = "Europe/Istanbul",
            Version = 1L,
            CreatedAtUtc = createdAt,
            UpdatedAtUtc = disabled
                ? createdAt.AddHours(1)
                : createdAt,
            DisabledAtUtc = disabled
                ? createdAt.AddHours(1)
                : null
        };

        foreach (var membership in memberships)
        {
            membership.WorkspaceId = workspace.Id;

            membership.Workspace = workspace;

            membership.JoinedAtUtc = createdAt;

            workspace.Members.Add(membership);
        }

        db.Workspaces.Add(workspace);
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
            string.IsNullOrWhiteSpace(
                response.CsrfToken));

        return response.CsrfToken;
    }

    private static async Task SignInAsync(
        HttpClient client,
        string email)
    {
        var csrfToken = await GetCsrfAsync(client);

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

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var user = await response.Content
            .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);

        Assert.Equal(email, user.Email);
    }

    private static void AssertNoStore(
        HttpResponseMessage response)
    {
        Assert.True(
            response.Headers.CacheControl?.NoStore
                == true);

        Assert.Null(
            response.Headers.Location);
    }

    private static async Task<JsonElement>
        AssertListingAsync(
            HttpResponseMessage response,
            int page,
            int pageSize,
            int totalItems,
            int totalPages,
            params int[] expectedIds)
    {
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        AssertNoStore(response);

        Assert.Null(response.Headers.ETag);

        Assert.Equal(
            "application/json",
            response.Content.Headers.ContentType
                ?.MediaType);

        var json = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        var properties = json
            .EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(
                name => name,
                StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[]
            {
                "items",
                "page",
                "pageSize",
                "totalItems",
                "totalPages"
            },
            properties);

        Assert.Equal(
            page,
            json.GetProperty("page").GetInt32());

        Assert.Equal(
            pageSize,
            json.GetProperty("pageSize").GetInt32());

        Assert.Equal(
            totalItems,
            json.GetProperty("totalItems").GetInt32());

        Assert.Equal(
            totalPages,
            json.GetProperty("totalPages").GetInt32());

        var items = json.GetProperty("items");

        Assert.Equal(
            JsonValueKind.Array,
            items.ValueKind);

        Assert.Equal(
            expectedIds.Length,
            items.GetArrayLength());

        var actualIds = items
            .EnumerateArray()
            .Select(item =>
                item.GetProperty("id").GetGuid())
            .ToArray();

        Assert.Equal(
            expectedIds.Select(WorkspaceId).ToArray(),
            actualIds);

        foreach (var item in items.EnumerateArray())
        {
            var fields = item
                .EnumerateObject()
                .Select(property => property.Name)
                .OrderBy(
                    name => name,
                    StringComparer.Ordinal)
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
                fields);

            Assert.Equal(
                "Europe/Istanbul",
                item.GetProperty("timeZone").GetString());

            Assert.Equal(
                1L,
                item.GetProperty("version").GetInt64());

            Assert.Equal(
                DateTimeKind.Utc,
                item.GetProperty("createdAtUtc")
                    .GetDateTime().Kind);
        }

        return json;
    }

    private static async Task<JsonElement>
        AssertProblemAsync(
            HttpResponseMessage response,
            HttpStatusCode expectedStatus,
            string expectedCode)
    {
        Assert.Equal(
            expectedStatus,
            response.StatusCode);

        AssertNoStore(response);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType
                ?.MediaType);

        var problem = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            (int)expectedStatus,
            problem.GetProperty("status").GetInt32());

        Assert.Equal(
            expectedCode,
            problem.GetProperty("code").GetString());

        Assert.False(
            string.IsNullOrWhiteSpace(
                problem.GetProperty("traceId")
                    .GetString()));

        Assert.False(
            string.IsNullOrWhiteSpace(
                problem.GetProperty("title")
                    .GetString()));

        return problem;
    }

    private static void AssertErrorField(
        JsonElement problem,
        string field)
    {
        var errors = problem.GetProperty("errors");

        Assert.Contains(
            errors.EnumerateObject(),
            property =>
                string.Equals(
                    property.Name,
                    field,
                    StringComparison.OrdinalIgnoreCase)
                && property.Value.GetArrayLength() > 0);
    }

    [Fact]
    public async Task List_UsesDefaultsAndExactContract()
    {
        using var client = CreateClient();

        await SignInAsync(
            client,
            CurrentEmail);

        // No CSRF or workspace-selection header.
        using var response =
            await client.GetAsync(Endpoint);

        var json = await AssertListingAsync(
            response,
            1, 20, 3, 1,
            3, 2, 1);

        var items = json.GetProperty("items");

        Assert.Equal(
            "member",
            items[0].GetProperty("currentUserRole")
                .GetString());

        Assert.Equal(
            "admin",
            items[1].GetProperty("currentUserRole")
                .GetString());

        Assert.Equal(
            "owner",
            items[2].GetProperty("currentUserRole")
                .GetString());

        Assert.Equal(
            "Workspace 3",
            items[0].GetProperty("name")
                .GetString());
    }

    [Theory]
    [InlineData(1, "3,2")]
    [InlineData(2, "1")]
    [InlineData(3, "")]
    public async Task List_BindsPaginationAndSortsResults(
        int page,
        string expectedIds)
    {
        using var client = CreateClient();

        await SignInAsync(
            client,
            CurrentEmail);

        using var response = await client.GetAsync(
            $"{Endpoint}?page={page}&pageSize=2");

        var ids = expectedIds
            .Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries)
            .Select(int.Parse)
            .ToArray();

        await AssertListingAsync(
            response,
            page, 2, 3, 2,
            ids);
    }

    [Fact]
    public async Task List_IgnoresUntrustedScopeAndIsolatesUsers()
    {
        using var currentClient = CreateClient();

        using var otherClient = CreateClient();

        await SignInAsync(
            currentClient,
            CurrentEmail);

        await SignInAsync(
            otherClient,
            OtherEmail);

        var url =
            $"{Endpoint}?page=1&pageSize=20" +
            $"&userId={otherUserId}" +
            $"&workspaceId={WorkspaceId(4)}" +
            "&role=owner";

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            url);

        request.Headers.Add(
            "X-Workspace-Id",
            WorkspaceId(4).ToString());

        using var currentResponse =
            await currentClient.SendAsync(request);

        var currentJson = await AssertListingAsync(
            currentResponse,
            1, 20, 3, 1,
            3, 2, 1);

        Assert.Equal(
            "member",
            currentJson.GetProperty("items")[0]
                .GetProperty("currentUserRole")
                .GetString());

        using var otherResponse =
            await otherClient.GetAsync(Endpoint);

        var otherJson = await AssertListingAsync(
            otherResponse,
            1, 20, 4, 1,
            5, 4, 3, 2);

        Assert.All(
            otherJson.GetProperty("items")
                .EnumerateArray(),
            item =>
            {
                Assert.Equal(
                    "owner",
                    item.GetProperty("currentUserRole")
                        .GetString());
            });
    }

    [Fact]
    public async Task List_ExistingUserWithoutMemberships_Returns200()
    {
        using var client = CreateClient();

        await SignInAsync(
            client,
            EmptyEmail);

        using var response =
            await client.GetAsync(Endpoint);

        await AssertListingAsync(
            response,
            1, 20, 0, 0);
    }

    [Theory]
    [InlineData("?page=0", "page")]
    [InlineData("?page=-1", "page")]
    [InlineData("?pageSize=0", "pageSize")]
    [InlineData("?pageSize=101", "pageSize")]
    [InlineData("?page=abc", "page")]
    [InlineData("?pageSize=abc", "pageSize")]
    [InlineData("?page=1.5", "page")]
    [InlineData("?page=2147483648", "page")]
    [InlineData(
        "?page=2147483647&pageSize=100",
        "page")]
    [InlineData("?page=", "page")]
    public async Task List_InvalidPagination_Returns400(
        string query,
        string expectedField)
    {
        using var client = CreateClient();

        await SignInAsync(
            client,
            CurrentEmail);

        using var response = await client.GetAsync(
            Endpoint + query);

        var problem = await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "VALIDATION_FAILED");

        AssertErrorField(
            problem,
            expectedField);

        if (query.Contains(
            "page=2147483647&pageSize=100",
            StringComparison.Ordinal))
        {
            AssertErrorField(
                problem,
                "pageSize");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("?page=abc")]
    public async Task List_Anonymous_Returns401(
        string query)
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(
            Endpoint + query);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");
    }

    [Fact]
    public async Task List_InvalidCookie_Returns401()
    {
        using var client = CreateClient(
            handleCookies: false);

        client.DefaultRequestHeaders.Add(
            "Cookie",
            "socialflow-dev=invalid-cookie");

        using var response =
            await client.GetAsync(Endpoint);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");
    }

    [Fact]
    public async Task List_DeletedUser_Returns401()
    {
        using var client = CreateClient();

        // Use a user without workspace relationships
        // so deletion is not blocked by foreign keys.
        await SignInAsync(
            client,
            EmptyEmail);

        using (var scope =
            factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<
                    UserManager<ApplicationUser>>();

            var user = await manager.FindByIdAsync(
                emptyUserId.ToString());

            Assert.NotNull(user);

            var result =
                await manager.DeleteAsync(user);

            Assert.True(result.Succeeded);
        }

        using var response =
            await client.GetAsync(Endpoint);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");
    }

    [Fact]
    public async Task List_AfterLogout_Returns401()
    {
        using var client = CreateClient();

        await SignInAsync(
            client,
            CurrentEmail);

        var csrfToken = await GetCsrfAsync(client);

        using var logoutRequest =
            new HttpRequestMessage(
                HttpMethod.Post,
                "/api/v1/auth/logout");

        logoutRequest.Headers.Add(
            "X-CSRF-TOKEN",
            csrfToken);

        using var logoutResponse =
            await client.SendAsync(logoutRequest);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logoutResponse.StatusCode);

        using var response =
            await client.GetAsync(Endpoint);

        await AssertProblemAsync(
            response,
            HttpStatusCode.Unauthorized,
            "UNAUTHORIZED");
    }

    [Fact]
    public async Task List_DoesNotRequireValidCsrfHeader()
    {
        using var client = CreateClient();

        await SignInAsync(
            client,
            CurrentEmail);

        using var request =
            new HttpRequestMessage(
                HttpMethod.Get,
                Endpoint);

        request.Headers.Add(
            "X-CSRF-TOKEN",
            "invalid-csrf-token");

        using var response =
            await client.SendAsync(request);

        await AssertListingAsync(
            response,
            1, 20, 3, 1,
            3, 2, 1);
    }

    [Fact]
    public async Task List_UnexpectedFailure_ReturnsSanitized500()
    {
        using var failureFactory =
            factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IWorkspaceService>();

                    services.AddScoped<IWorkspaceService>(
                        _ => new FailingWorkspaceService());
                });
            });

        using var client = failureFactory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                AllowAutoRedirect = false
            });

        await SignInAsync(
            client,
            CurrentEmail);

        using var response =
            await client.GetAsync(Endpoint);

        var problem = await AssertProblemAsync(
            response,
            HttpStatusCode.InternalServerError,
            "INTERNAL_ERROR");

        Assert.Equal(
            "An unexpected error occurred.",
            problem.GetProperty("detail")
                .GetString());

        Assert.DoesNotContain(
            FailingWorkspaceService.InternalMessage,
            problem.GetRawText());
    }

    private async Task UpdateMembershipAsync(
        int workspaceNumber,
        Guid memberUserId,
        Action<WorkspaceMember> update)
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var membership = await db.WorkspaceMembers
            .SingleAsync(member =>
                member.WorkspaceId == WorkspaceId(workspaceNumber)
                && member.UserId == memberUserId);

        update(membership);

        await db.SaveChangesAsync();
    }

    private async Task UpdateWorkspaceAsync(
        int workspaceNumber,
        Action<Workspace> update)
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var workspace = await db.Workspaces
            .SingleAsync(item =>
                item.Id == WorkspaceId(workspaceNumber));

        update(workspace);

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task List_MembershipRevokedDuringSession_RemovesWorkspace()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var before = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            before, 1, 20, 3, 1, 3, 2, 1);

        await UpdateMembershipAsync(
            3, userId,
            member => member.RevokedAtUtc = DateTime.UtcNow);

        using var after = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            after, 1, 20, 2, 1, 2, 1);
    }

    [Fact]
    public async Task List_WorkspaceDisabledDuringSession_RemovesWorkspace()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var before = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            before, 1, 20, 3, 1, 3, 2, 1);

        await UpdateWorkspaceAsync(
            2,
            workspace =>
            {
                var now = DateTime.UtcNow;

                workspace.DisabledAtUtc = now;
                workspace.UpdatedAtUtc = now;
            });

        using var after = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            after, 1, 20, 2, 1, 3, 1);
    }

    [Fact]
    public async Task List_RoleChangedDuringSession_ReturnsCurrentRole()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var before = await client.GetAsync(Endpoint);

        var beforeJson = await AssertListingAsync(
            before, 1, 20, 3, 1, 3, 2, 1);

        Assert.Equal(
            "admin",
            beforeJson.GetProperty("items")[1]
                .GetProperty("currentUserRole")
                .GetString());

        await UpdateMembershipAsync(
            2, userId,
            member => member.Role = WorkspaceRole.Member);

        using var after = await client.GetAsync(Endpoint);

        var afterJson = await AssertListingAsync(
            after, 1, 20, 3, 1, 3, 2, 1);

        Assert.Equal(
            "member",
            afterJson.GetProperty("items")[1]
                .GetProperty("currentUserRole")
                .GetString());
    }

    [Fact]
    public async Task List_RestoredMembership_BecomesVisible()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var before = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            before, 1, 20, 3, 1, 3, 2, 1);

        await UpdateMembershipAsync(
            5, userId,
            member => member.RevokedAtUtc = null);

        using var after = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            after, 1, 20, 4, 1, 5, 3, 2, 1);
    }

    [Fact]
    public async Task List_NewMembershipDuringSession_BecomesVisible()
    {
        using var client = CreateClient();

        await SignInAsync(client, EmptyEmail);

        using var before = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            before, 1, 20, 0, 0);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            db.WorkspaceMembers.Add(
                new WorkspaceMember
                {
                    WorkspaceId = WorkspaceId(4),
                    UserId = emptyUserId,
                    Role = WorkspaceRole.Member,
                    JoinedAtUtc = DateTime.UtcNow
                });

            await db.SaveChangesAsync();
        }

        using var after = await client.GetAsync(Endpoint);

        var json = await AssertListingAsync(
            after, 1, 20, 1, 1, 4);

        Assert.Equal(
            "member",
            json.GetProperty("items")[0]
                .GetProperty("currentUserRole")
                .GetString());
    }

    [Fact]
    public async Task List_AllMembershipsRevoked_ReturnsEmpty200()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var before = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            before, 1, 20, 3, 1, 3, 2, 1);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var memberships = await db.WorkspaceMembers
                .Where(member =>
                    member.UserId == userId
                    && member.RevokedAtUtc == null)
                .ToListAsync();

            foreach (var membership in memberships)
            {
                membership.RevokedAtUtc = DateTime.UtcNow;
            }

            await db.SaveChangesAsync();
        }

        using var after = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            after, 1, 20, 0, 0);
    }

    [Fact]
    public async Task List_ParallelRequests_IsolateUsersAndTotals()
    {
        using var currentClient = CreateClient();
        using var otherClient = CreateClient();
        using var emptyClient = CreateClient();

        await SignInAsync(currentClient, CurrentEmail);
        await SignInAsync(otherClient, OtherEmail);
        await SignInAsync(emptyClient, EmptyEmail);

        var responses = await Task.WhenAll(
            currentClient.GetAsync(
                $"{Endpoint}?page=1&pageSize=2"),

            otherClient.GetAsync(
                $"{Endpoint}?page=1&pageSize=2"),

            emptyClient.GetAsync(
                $"{Endpoint}?page=1&pageSize=2"));

        using var currentResponse = responses[0];
        using var otherResponse = responses[1];
        using var emptyResponse = responses[2];

        await AssertListingAsync(
            currentResponse, 1, 2, 3, 2, 3, 2);

        await AssertListingAsync(
            otherResponse, 1, 2, 4, 2, 5, 4);

        await AssertListingAsync(
            emptyResponse, 1, 2, 0, 0);
    }

    [Fact]
    public async Task List_MembershipChange_UpdatesOnlyAffectedUserTotals()
    {
        using var currentClient = CreateClient();
        using var otherClient = CreateClient();

        await SignInAsync(currentClient, CurrentEmail);
        await SignInAsync(otherClient, OtherEmail);

        using var before = await currentClient.GetAsync(
            $"{Endpoint}?page=2&pageSize=2");

        await AssertListingAsync(
            before, 2, 2, 3, 2, 1);

        await UpdateMembershipAsync(
            3, userId,
            member => member.RevokedAtUtc = DateTime.UtcNow);

        using var currentResponse = await currentClient.GetAsync(
            $"{Endpoint}?page=2&pageSize=2");

        await AssertListingAsync(
            currentResponse, 2, 2, 2, 1);

        using var otherResponse = await otherClient.GetAsync(
            $"{Endpoint}?page=2&pageSize=2");

        await AssertListingAsync(
            otherResponse, 2, 2, 4, 2, 3, 2);
    }

    [Fact]
    public async Task List_CreatorWithoutActiveMembership_CannotSeeWorkspace()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        await UpdateMembershipAsync(
            1, userId,
            member => member.RevokedAtUtc = DateTime.UtcNow);

        using var response = await client.GetAsync(Endpoint);

        await AssertListingAsync(
            response, 1, 20, 2, 1, 3, 2);
    }

    [Fact]
    public async Task List_MinimumPageSize_ReturnsSingleItem()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var response = await client.GetAsync(
            $"{Endpoint}?page=2&pageSize=1");

        await AssertListingAsync(
            response, 2, 1, 3, 3, 2);
    }

    [Fact]
    public async Task List_MaximumPageSize_ReturnsScopedItems()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var response = await client.GetAsync(
            $"{Endpoint}?page=1&pageSize=100");

        await AssertListingAsync(
            response, 1, 100, 3, 1, 3, 2, 1);
    }

    [Fact]
    public async Task List_MaximumValidPageNumber_ReturnsEmpty200()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        using var response = await client.GetAsync(
            $"{Endpoint}?page={int.MaxValue}&pageSize=1");

        await AssertListingAsync(
            response, int.MaxValue, 1, 3, 3);
    }

    [Fact]
    public async Task List_MaximumValidOffsetForPageSize100_ReturnsEmpty200()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        const int page = 21_474_837;

        using var response = await client.GetAsync(
            $"{Endpoint}?page={page}&pageSize=100");

        await AssertListingAsync(
            response, page, 100, 3, 1);
    }

    [Fact]
    public async Task List_FirstOverflowingOffsetForPageSize100_Returns400()
    {
        using var client = CreateClient();

        await SignInAsync(client, CurrentEmail);

        const int page = 21_474_838;

        using var response = await client.GetAsync(
            $"{Endpoint}?page={page}&pageSize=100");

        var problem = await AssertProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "VALIDATION_FAILED");

        AssertErrorField(problem, "page");
        AssertErrorField(problem, "pageSize");
    }

    private sealed class FailingWorkspaceService
        : IWorkspaceService
    {
        public const string InternalMessage =
            "Simulated database diagnostic details.";

        public Task<WorkspaceListResult> ListAsync(
            Guid userId,
            WorkspaceListRequest request,
            CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException(
                InternalMessage);
        }

        public Task<WorkspaceCreationResult> CreateAsync(
            Guid userId,
            CreateWorkspaceRequest request,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<WorkspaceStatusResponse?> GetStatusAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}