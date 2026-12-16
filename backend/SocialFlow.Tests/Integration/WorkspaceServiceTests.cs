using Microsoft.EntityFrameworkCore;
using Npgsql;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.Workspaces;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class WorkspaceServiceTests : IAsyncLifetime
{
    private readonly Guid userId = Guid.NewGuid();

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_service_test")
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

        db.Users.Add(new ApplicationUser
        {
            Id = userId,
            FullName = "Workspace Test User",
            UserName = "workspace@example.test",
            NormalizedUserName = "WORKSPACE@EXAMPLE.TEST",
            Email = "workspace@example.test",
            NormalizedEmail = "WORKSPACE@EXAMPLE.TEST",
            EmailConfirmed = true
        });

        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await postgres.DisposeAsync();
    }

    [Fact]
    public async Task CreateAsync_CreatesWorkspaceAndOwner()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var request = new CreateWorkspaceRequest
        {
            Name = "  KodnaSoft Studio  ",
            TimeZone = "  Europe/Berlin  "
        };

        var result = await service.CreateAsync(
            userId,
            request);

        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorCode);

        var response = Assert.IsType<WorkspaceResponse>(
            result.Workspace);

        Assert.NotEqual(Guid.Empty, response.Id);
        Assert.Equal("KodnaSoft Studio", response.Name);
        Assert.Equal("Europe/Berlin", response.TimeZone);
        Assert.Equal("owner", response.CurrentUserRole);
        Assert.Equal(1L, response.Version);

        Assert.Equal(
            DateTimeKind.Utc,
            response.CreatedAtUtc.Kind);

        // Verify persisted data using a fresh DbContext.
        await using var verificationDb = CreateContext();

        var workspace = await verificationDb.Workspaces
            .Include(item => item.Members)
            .SingleAsync();

        Assert.Equal(response.Id, workspace.Id);
        Assert.Equal(userId, workspace.CreatedByUserId);
        Assert.Equal(response.Name, workspace.Name);
        Assert.Equal(response.TimeZone, workspace.TimeZone);
        Assert.Equal(1L, workspace.Version);
        Assert.Null(workspace.DisabledAtUtc);

        var owner = Assert.Single(workspace.Members);

        Assert.Equal(workspace.Id, owner.WorkspaceId);
        Assert.Equal(userId, owner.UserId);
        Assert.Equal(WorkspaceRole.Owner, owner.Role);
        Assert.Equal(workspace.CreatedAtUtc, owner.JoinedAtUtc);
        Assert.Null(owner.RevokedAtUtc);
    }

    [Fact]
    public async Task CreateAsync_AllowsMultipleWorkspaces()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var first = await service.CreateAsync(
            userId,
            new CreateWorkspaceRequest
            {
                Name = "First Workspace"
            });

        var second = await service.CreateAsync(
            userId,
            new CreateWorkspaceRequest
            {
                Name = "Second Workspace"
            });

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);

        Assert.NotEqual(
            first.Workspace!.Id,
            second.Workspace!.Id);

        Assert.Equal(
            "Europe/Istanbul",
            first.Workspace.TimeZone);

        Assert.Equal(
            "Europe/Istanbul",
            second.Workspace.TimeZone);

        await using var verificationDb = CreateContext();

        Assert.Equal(
            2,
            await verificationDb.Workspaces.CountAsync());

        Assert.Equal(
            2,
            await verificationDb.WorkspaceMembers.CountAsync(
                member =>
                    member.UserId == userId &&
                    member.Role == WorkspaceRole.Owner));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateAsync_RejectsInvalidUser(
        bool useEmptyId)
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var invalidUserId = useEmptyId
            ? Guid.Empty
            : Guid.NewGuid();

        var result = await service.CreateAsync(
            invalidUserId,
            new CreateWorkspaceRequest
            {
                Name = "Unauthorized Workspace"
            });

        Assert.False(result.Succeeded);
        Assert.Null(result.Workspace);
        Assert.Equal("UNAUTHORIZED", result.ErrorCode);

        Assert.Equal(0, await db.Workspaces.CountAsync());
        Assert.Equal(0, await db.WorkspaceMembers.CountAsync());
    }

    [Theory]
    [InlineData(null, null, "name")]
    [InlineData("Test Workspace", "Invalid/Zone", "timeZone")]
    public async Task CreateAsync_RejectsInvalidRequest(
        string? name,
        string? timeZone,
        string expectedField)
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        var request = new CreateWorkspaceRequest
        {
            Name = name!,
            TimeZone = timeZone
        };

        var result = await service.CreateAsync(
            userId,
            request);

        Assert.False(result.Succeeded);
        Assert.Null(result.Workspace);

        Assert.Equal(
            "VALIDATION_FAILED",
            result.ErrorCode);

        Assert.NotNull(result.Errors);

        Assert.True(
            result.Errors.ContainsKey(expectedField));

        Assert.Equal(0, await db.Workspaces.CountAsync());
        Assert.Equal(0, await db.WorkspaceMembers.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_RollsBackWhenMembershipFails()
    {
        await using var db = CreateContext();

        // Force membership insertion to fail.
        // This constraint exists only in this test database.
        await db.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE "WorkspaceMembers"
            ADD CONSTRAINT "CK_Test_RejectMembership"
            CHECK (false);
            """);

        IWorkspaceService service = new WorkspaceService(db);

        var request = new CreateWorkspaceRequest
        {
            Name = "Rollback Workspace"
        };

        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                async () =>
                {
                    await service.CreateAsync(
                        userId,
                        request);
                });

        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            postgresException.SqlState);

        Assert.Equal(
            "CK_Test_RejectMembership",
            postgresException.ConstraintName);

        // Use a fresh context to verify actual database state.
        await using var verificationDb = CreateContext();

        Assert.Equal(
            0,
            await verificationDb.Workspaces.CountAsync());

        Assert.Equal(
            0,
            await verificationDb.WorkspaceMembers.CountAsync());

        Assert.Equal(
            1,
            await verificationDb.Users.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_RespectsCancellation()
    {
        await using var db = CreateContext();

        IWorkspaceService service = new WorkspaceService(db);

        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () =>
            {
                await service.CreateAsync(
                    userId,
                    new CreateWorkspaceRequest
                    {
                        Name = "Cancelled Workspace"
                    },
                    cancellation.Token);
            });

        Assert.Equal(0, await db.Workspaces.CountAsync());
        Assert.Equal(0, await db.WorkspaceMembers.CountAsync());
    }
}