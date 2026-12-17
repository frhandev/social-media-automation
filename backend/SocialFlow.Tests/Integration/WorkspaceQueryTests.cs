using Microsoft.EntityFrameworkCore;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.Workspaces;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class WorkspaceQueryTests : IAsyncLifetime
{
    private readonly Guid userId = Guid.NewGuid();

    private readonly Guid otherUserId = Guid.NewGuid();

    private readonly Guid emptyUserId = Guid.NewGuid();

    private Guid ownerWorkspaceId;

    private static readonly DateTime CreatedAt = new(
        2026, 12, 16, 9, 0, 0,
        DateTimeKind.Utc);

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_query_test")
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

        // Current user is the owner.
        var ownerWorkspace = AddWorkspace(
            db,
            "Owner Studio",
            userId,
            false,
            CreateMembership(
                userId,
                WorkspaceRole.Owner));

        ownerWorkspaceId = ownerWorkspace.Id;

        // Current user is an administrator.
        AddWorkspace(
            db,
            "Admin Studio",
            otherUserId,
            false,
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner),
            CreateMembership(
                userId,
                WorkspaceRole.Admin));

        // Current user is a regular member.
        AddWorkspace(
            db,
            "Member Studio",
            otherUserId,
            false,
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner),
            CreateMembership(
                userId,
                WorkspaceRole.Member));

        // Current user created the workspace,
        // but their membership is revoked.
        AddWorkspace(
            db,
            "Former Studio",
            userId,
            false,
            CreateMembership(
                userId,
                WorkspaceRole.Owner,
                revoked: true),
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner));

        // Workspace belongs exclusively to another user.
        AddWorkspace(
            db,
            "Private Studio",
            otherUserId,
            false,
            CreateMembership(
                otherUserId,
                WorkspaceRole.Owner));

        // Current user has an active membership,
        // but the workspace is disabled.
        AddWorkspace(
            db,
            "Disabled Studio",
            userId,
            true,
            CreateMembership(
                userId,
                WorkspaceRole.Owner));

        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await postgres.DisposeAsync();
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
            JoinedAtUtc = CreatedAt,
            RevokedAtUtc = revoked
                ? CreatedAt.AddHours(1)
                : null
        };
    }

    private static Workspace AddWorkspace(
        ApplicationDbContext db,
        string name,
        Guid creatorId,
        bool disabled,
        params WorkspaceMember[] memberships)
    {
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            CreatedByUserId = creatorId,
            Name = name,
            TimeZone = "Europe/Berlin",
            Version = 3L,
            CreatedAtUtc = CreatedAt,
            UpdatedAtUtc = CreatedAt,
            DisabledAtUtc = disabled
                ? CreatedAt.AddHours(1)
                : null
        };

        foreach (var membership in memberships)
        {
            membership.WorkspaceId = workspace.Id;
            membership.Workspace = workspace;

            workspace.Members.Add(membership);
        }

        db.Workspaces.Add(workspace);

        return workspace;
    }

    [Fact]
    public async Task Query_ReturnsOnlyActiveMemberships()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        var memberships = await service
            .QueryActiveMemberships(userId)
            .Include(member => member.Workspace)
            .ToListAsync();

        Assert.Equal(3, memberships.Count);

        Assert.All(memberships, member =>
        {
            Assert.Equal(userId, member.UserId);
            Assert.Null(member.RevokedAtUtc);
            Assert.Null(member.Workspace.DisabledAtUtc);
        });

        var names = memberships
            .Select(member => member.Workspace.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[]
            {
                "Admin Studio",
                "Member Studio",
                "Owner Studio"
            },
            names);
    }

    [Fact]
    public async Task Projection_ReturnsCorrectRolesAndFields()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        var query = service.QueryActiveMemberships(userId);

        var results = await WorkspaceService
            .ProjectWorkspaces(query)
            .ToListAsync();

        Assert.Equal(3, results.Count);

        var workspaces = results.ToDictionary(
            workspace => workspace.Name);

        var owner = workspaces["Owner Studio"];

        Assert.Equal(ownerWorkspaceId, owner.Id);
        Assert.Equal("owner", owner.CurrentUserRole);
        Assert.Equal("Europe/Berlin", owner.TimeZone);
        Assert.Equal(3L, owner.Version);
        Assert.Equal(CreatedAt, owner.CreatedAtUtc);

        Assert.Equal(
            DateTimeKind.Utc,
            owner.CreatedAtUtc.Kind);

        Assert.Equal(
            "admin",
            workspaces["Admin Studio"].CurrentUserRole);

        Assert.Equal(
            "member",
            workspaces["Member Studio"].CurrentUserRole);

        Assert.All(results, workspace =>
        {
            Assert.NotEqual(Guid.Empty, workspace.Id);
            Assert.Equal("Europe/Berlin", workspace.TimeZone);
            Assert.Equal(3L, workspace.Version);
            Assert.Equal(CreatedAt, workspace.CreatedAtUtc);
        });
    }

    [Fact]
    public async Task Query_IsolatesUsersAndFilteredCounts()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        var currentUserQuery =
            service.QueryActiveMemberships(userId);

        var otherUserQuery =
            service.QueryActiveMemberships(otherUserId);

        Assert.Equal(
            3,
            await currentUserQuery.CountAsync());

        Assert.Equal(
            4,
            await otherUserQuery.CountAsync());

        var otherUserWorkspaces = await WorkspaceService
            .ProjectWorkspaces(otherUserQuery)
            .ToListAsync();

        var names = otherUserWorkspaces
            .Select(workspace => workspace.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[]
            {
                "Admin Studio",
                "Former Studio",
                "Member Studio",
                "Private Studio"
            },
            names);

        Assert.All(otherUserWorkspaces, workspace =>
        {
            Assert.Equal("owner", workspace.CurrentUserRole);
        });

        Assert.DoesNotContain(
            otherUserWorkspaces,
            workspace => workspace.Id == ownerWorkspaceId);
    }

    [Fact]
    public async Task Query_ReturnsEmptyForUserWithoutMemberships()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        var query =
            service.QueryActiveMemberships(emptyUserId);

        var results = await WorkspaceService
            .ProjectWorkspaces(query)
            .ToListAsync();

        Assert.Empty(results);
    }

    [Fact]
    public async Task Query_ReturnsEmptyForUnknownUser()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        var query =
            service.QueryActiveMemberships(Guid.NewGuid());

        var results = await WorkspaceService
            .ProjectWorkspaces(query)
            .ToListAsync();

        Assert.Empty(results);
    }

    [Fact]
    public async Task Query_ReturnsEmptyForEmptyUserId()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        var query =
            service.QueryActiveMemberships(Guid.Empty);

        var results = await WorkspaceService
            .ProjectWorkspaces(query)
            .ToListAsync();

        Assert.Empty(results);
    }

    [Fact]
    public async Task Query_DoesNotTrackReadOnlyEntities()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        var memberships = await service
            .QueryActiveMemberships(userId)
            .Include(member => member.Workspace)
            .ToListAsync();

        Assert.Equal(3, memberships.Count);

        Assert.Empty(db.ChangeTracker.Entries());

        var results = await WorkspaceService
            .ProjectWorkspaces(
                service.QueryActiveMemberships(userId))
            .ToListAsync();

        Assert.Equal(3, results.Count);

        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Query_UsesDeferredExecution()
    {
        await using var db = CreateContext();

        var service = new WorkspaceService(db);

        // Build the query without executing it.
        var query = WorkspaceService.ProjectWorkspaces(
            service.QueryActiveMemberships(userId));

        // Insert another workspace after building the query.
        Guid newWorkspaceId;

        await using (var writerDb = CreateContext())
        {
            var workspace = AddWorkspace(
                writerDb,
                "New Studio",
                userId,
                false,
                CreateMembership(
                    userId,
                    WorkspaceRole.Owner));

            newWorkspaceId = workspace.Id;

            await writerDb.SaveChangesAsync();
        }

        // Execute the original query.
        var results = await query.ToListAsync();

        Assert.Equal(4, results.Count);

        Assert.Contains(
            results,
            workspace =>
                workspace.Id == newWorkspaceId &&
                workspace.CurrentUserRole == "owner");
    }
}