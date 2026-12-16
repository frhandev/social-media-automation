using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.Workspaces;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class WorkspacePaginationTests : IAsyncLifetime
{
    private readonly Guid userId = Guid.NewGuid();

    private readonly Guid otherUserId = Guid.NewGuid();

    private readonly Guid emptyUserId = Guid.NewGuid();

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_pagination_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

    private ApplicationDbContext CreateContext()
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(postgres.GetConnectionString())
                .Options;

        return new ApplicationDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();

        await using var db = CreateContext();

        await db.Database.MigrateAsync();

        db.Users.AddRange(
            CreateUser(userId, "current"),
            CreateUser(otherUserId, "other"),
            CreateUser(emptyUserId, "empty"));

        await db.SaveChangesAsync();

        AddWorkspace(
            db, 1, 10, userId, false,
            CreateMembership(userId, WorkspaceRole.Owner));

        AddWorkspace(
            db, 2, 16, otherUserId, false,
            CreateMembership(otherUserId, WorkspaceRole.Owner),
            CreateMembership(userId, WorkspaceRole.Admin));

        AddWorkspace(
            db, 3, 16, otherUserId, false,
            CreateMembership(otherUserId, WorkspaceRole.Owner),
            CreateMembership(userId, WorkspaceRole.Member));

        AddWorkspace(
            db, 4, 14, userId, false,
            CreateMembership(userId, WorkspaceRole.Owner));

        AddWorkspace(
            db, 5, 14, userId, false,
            CreateMembership(userId, WorkspaceRole.Owner));

        // Private workspace belonging to another user.
        AddWorkspace(
            db, 6, 16, otherUserId, false,
            CreateMembership(otherUserId, WorkspaceRole.Owner));

        // Current user's membership is revoked.
        AddWorkspace(
            db, 7, 16, otherUserId, false,
            CreateMembership(otherUserId, WorkspaceRole.Owner),
            CreateMembership(
                userId,
                WorkspaceRole.Member,
                revoked: true));

        // Current user has an active membership,
        // but the workspace is disabled.
        AddWorkspace(
            db, 8, 16, userId, true,
            CreateMembership(userId, WorkspaceRole.Owner));

        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await postgres.DisposeAsync();
    }

    private static Guid WorkspaceId(int number)
    {
        return Guid.Parse(
            $"00000000-0000-0000-0000-{number:D12}");
    }

    private static ApplicationUser CreateUser(
        Guid id,
        string name)
    {
        var email = $"{name}@example.test";

        return new ApplicationUser
        {
            Id = id,
            FullName = $"{name} test user",
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true
        };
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
        int createdDay,
        Guid creatorId,
        bool disabled,
        params WorkspaceMember[] memberships)
    {
        var createdAt = new DateTime(
            2026, 12, createdDay, 9, 0, 0,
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

    private static PagedResponse<WorkspaceResponse>
        AssertSuccessful(WorkspaceListResult result)
    {
        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorCode);
        Assert.Null(result.Errors);

        return Assert.IsType<PagedResponse<WorkspaceResponse>>(
            result.Response);
    }

    [Fact]
    public async Task ListAsync_UsesDefaultPagination()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var result = await service.ListAsync(
            userId,
            new WorkspaceListRequest());

        var response = AssertSuccessful(result);

        Assert.Equal(1, response.Page);
        Assert.Equal(20, response.PageSize);
        Assert.Equal(5, response.TotalItems);
        Assert.Equal(1, response.TotalPages);
        Assert.Equal(5, response.Items.Count);

        var expected = new[] { 3, 2, 5, 4, 1 }
            .Select(WorkspaceId)
            .ToArray();

        Assert.Equal(
            expected,
            response.Items.Select(item => item.Id).ToArray());

        Assert.Equal("member", response.Items[0].CurrentUserRole);
        Assert.Equal("admin", response.Items[1].CurrentUserRole);
        Assert.Equal("owner", response.Items[2].CurrentUserRole);

        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(1, "3,2")]
    [InlineData(2, "5,4")]
    [InlineData(3, "1")]
    public async Task ListAsync_ReturnsDeterministicallySortedPage(
        int page,
        string expectedIds)
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var request = new WorkspaceListRequest
        {
            Page = page,
            PageSize = 2
        };

        var response = AssertSuccessful(
            await service.ListAsync(userId, request));

        Assert.Equal(page, response.Page);
        Assert.Equal(2, response.PageSize);
        Assert.Equal(5, response.TotalItems);
        Assert.Equal(3, response.TotalPages);

        var expected = expectedIds
            .Split(',')
            .Select(value => WorkspaceId(int.Parse(value)))
            .ToArray();

        Assert.Equal(
            expected,
            response.Items.Select(item => item.Id).ToArray());

        Assert.InRange(response.Items.Count, 1, 2);
    }

    [Theory]
    [InlineData(4, 2, 3)]
    [InlineData(int.MaxValue, 1, 5)]
    public async Task ListAsync_ReturnsEmptyOutOfRangePage(
        int page,
        int pageSize,
        int expectedTotalPages)
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var response = AssertSuccessful(
            await service.ListAsync(
                userId,
                new WorkspaceListRequest
                {
                    Page = page,
                    PageSize = pageSize
                }));

        Assert.Empty(response.Items);

        Assert.Equal(page, response.Page);
        Assert.Equal(pageSize, response.PageSize);
        Assert.Equal(5, response.TotalItems);

        Assert.Equal(
            expectedTotalPages,
            response.TotalPages);
    }

    [Fact]
    public async Task ListAsync_IsolatesItemsAndPaginationTotals()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var response = AssertSuccessful(
            await service.ListAsync(
                otherUserId,
                new WorkspaceListRequest
                {
                    Page = 1,
                    PageSize = 2
                }));

        Assert.Equal(4, response.TotalItems);
        Assert.Equal(2, response.TotalPages);

        Assert.Equal(
            new[] { WorkspaceId(7), WorkspaceId(6) },
            response.Items.Select(item => item.Id).ToArray());

        Assert.All(response.Items, item =>
        {
            Assert.Equal("owner", item.CurrentUserRole);
        });

        var currentUserResponse = AssertSuccessful(
            await service.ListAsync(
                userId,
                new WorkspaceListRequest()));

        Assert.Equal(5, currentUserResponse.TotalItems);

        Assert.DoesNotContain(
            currentUserResponse.Items,
            item => item.Id == WorkspaceId(6) ||
                    item.Id == WorkspaceId(7) ||
                    item.Id == WorkspaceId(8));
    }

    [Fact]
    public async Task ListAsync_ReturnsEmptyForExistingUser()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var response = AssertSuccessful(
            await service.ListAsync(
                emptyUserId,
                new WorkspaceListRequest()));

        Assert.Empty(response.Items);

        Assert.Equal(1, response.Page);
        Assert.Equal(20, response.PageSize);
        Assert.Equal(0, response.TotalItems);
        Assert.Equal(0, response.TotalPages);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ListAsync_RejectsInvalidIdentity(
        bool useEmptyId)
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var invalidUserId = useEmptyId
            ? Guid.Empty
            : Guid.NewGuid();

        var result = await service.ListAsync(
            invalidUserId,
            new WorkspaceListRequest());

        Assert.False(result.Succeeded);
        Assert.Null(result.Response);
        Assert.Equal("UNAUTHORIZED", result.ErrorCode);
        Assert.Null(result.Errors);
    }

    [Theory]
    [InlineData(0, 20, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, 101, "pageSize")]
    [InlineData(int.MaxValue, 100, "page")]
    public async Task ListAsync_RejectsInvalidPagination(
        int page,
        int pageSize,
        string expectedField)
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var result = await service.ListAsync(
            userId,
            new WorkspaceListRequest
            {
                Page = page,
                PageSize = pageSize
            });

        Assert.False(result.Succeeded);
        Assert.Null(result.Response);

        Assert.Equal(
            "VALIDATION_FAILED",
            result.ErrorCode);

        Assert.NotNull(result.Errors);

        Assert.Contains(
            expectedField,
            result.Errors.Keys);

        if (page == int.MaxValue)
        {
            Assert.Contains("page", result.Errors.Keys);
            Assert.Contains("pageSize", result.Errors.Keys);
        }
    }

    [Fact]
    public async Task ListAsync_RespectsCancellation()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () =>
            {
                await service.ListAsync(
                    userId,
                    new WorkspaceListRequest(),
                    cancellation.Token);
            });
    }

    [Fact]
    public async Task ListAsync_RejectsNullRequest()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        await Assert.ThrowsAsync<ArgumentNullException>(
            async () =>
            {
                await service.ListAsync(userId, null!);
            });
    }
}