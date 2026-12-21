using Microsoft.EntityFrameworkCore;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.Workspaces;
using Testcontainers.PostgreSql;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Workspaces;
using SocialFlow.Tests.Infrastructure;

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

    [Theory]
    [InlineData("Owner Studio", "owner")]
    [InlineData("Admin Studio", "admin")]
    [InlineData("Member Studio", "member")]
    public async Task ResolveActiveWorkspaceAsync_ReturnsActiveMember(
    string workspaceName,
    string expectedRole)
    {
        await using var db = CreateContext();

        var workspaceId = await db.Workspaces
            .Where(workspace => workspace.Name == workspaceName)
            .Select(workspace => workspace.Id)
            .SingleAsync();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var result = await validator.ResolveActiveWorkspaceAsync(
            userId,
            workspaceId);

        Assert.NotNull(result);
        Assert.Equal(workspaceId, result.Id);
        Assert.Equal(workspaceName, result.Name);
        Assert.Equal(expectedRole, result.Role);

        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("Former Studio")]
    [InlineData("Private Studio")]
    [InlineData("Disabled Studio")]
    public async Task ResolveActiveWorkspaceAsync_RejectsUnavailableWorkspace(
        string workspaceName)
    {
        await using var db = CreateContext();

        var workspaceId = await db.Workspaces
            .Where(workspace => workspace.Name == workspaceName)
            .Select(workspace => workspace.Id)
            .SingleAsync();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var result = await validator.ResolveActiveWorkspaceAsync(
            userId,
            workspaceId);

        Assert.Null(result);
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_RejectsUnknownWorkspace()
    {
        await using var db = CreateContext();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var result = await validator.ResolveActiveWorkspaceAsync(
            userId,
            Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_RejectsUnknownUser()
    {
        await using var db = CreateContext();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var result = await validator.ResolveActiveWorkspaceAsync(
            Guid.NewGuid(),
            ownerWorkspaceId);

        Assert.Null(result);
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_RejectsUserWithoutMembership()
    {
        await using var db = CreateContext();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var result = await validator.ResolveActiveWorkspaceAsync(
            emptyUserId,
            ownerWorkspaceId);

        Assert.Null(result);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ResolveActiveWorkspaceAsync_RejectsEmptyIdentifiers(
        bool emptyUser,
        bool emptyWorkspace)
    {
        await using var db = CreateContext();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var result = await validator.ResolveActiveWorkspaceAsync(
            emptyUser ? Guid.Empty : userId,
            emptyWorkspace ? Guid.Empty : ownerWorkspaceId);

        Assert.Null(result);
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_UsesCurrentRole()
    {
        await using var db = CreateContext();

        var workspaceId = await db.Workspaces
            .Where(workspace => workspace.Name == "Admin Studio")
            .Select(workspace => workspace.Id)
            .SingleAsync();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var first = await validator.ResolveActiveWorkspaceAsync(
            userId,
            workspaceId);

        Assert.NotNull(first);
        Assert.Equal("admin", first.Role);

        await using (var writerDb = CreateContext())
        {
            var membership = await writerDb.WorkspaceMembers
                .SingleAsync(member =>
                    member.UserId == userId &&
                    member.WorkspaceId == workspaceId);

            membership.Role = WorkspaceRole.Member;

            await writerDb.SaveChangesAsync();
        }

        var second = await validator.ResolveActiveWorkspaceAsync(
            userId,
            workspaceId);

        Assert.NotNull(second);
        Assert.Equal("member", second.Role);
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_RejectsRevokedMembership()
    {
        await using var db = CreateContext();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var first = await validator.ResolveActiveWorkspaceAsync(
            userId,
            ownerWorkspaceId);

        Assert.NotNull(first);

        await using (var writerDb = CreateContext())
        {
            var membership = await writerDb.WorkspaceMembers
                .SingleAsync(member =>
                    member.UserId == userId &&
                    member.WorkspaceId == ownerWorkspaceId);

            membership.RevokedAtUtc = DateTime.UtcNow;

            await writerDb.SaveChangesAsync();
        }

        var second = await validator.ResolveActiveWorkspaceAsync(
            userId,
            ownerWorkspaceId);

        Assert.Null(second);
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_RejectsNewlyDisabledWorkspace()
    {
        await using var db = CreateContext();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        var first = await validator.ResolveActiveWorkspaceAsync(
            userId,
            ownerWorkspaceId);

        Assert.NotNull(first);

        await using (var writerDb = CreateContext())
        {
            var workspace = await writerDb.Workspaces
                .SingleAsync(item =>
                    item.Id == ownerWorkspaceId);

            workspace.DisabledAtUtc = DateTime.UtcNow;
            workspace.UpdatedAtUtc = DateTime.UtcNow;
            workspace.Version++;

            await writerDb.SaveChangesAsync();
        }

        var second = await validator.ResolveActiveWorkspaceAsync(
            userId,
            ownerWorkspaceId);

        Assert.Null(second);
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_RespectsCancellation()
    {
        await using var db = CreateContext();

        IWorkspaceMembershipValidator validator =
            new WorkspaceService(db);

        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => validator.ResolveActiveWorkspaceAsync(
                userId,
                ownerWorkspaceId,
                cancellation.Token));
    }

    [Fact]
    public async Task ResolveActiveWorkspaceAsync_IsRegisteredInDependencyInjection()
    {
        using var factory = new SocialFlowApiFactory(
            postgres.GetConnectionString());

        using var scope = factory.Services.CreateScope();

        var workspaceService = scope.ServiceProvider
            .GetRequiredService<IWorkspaceService>();

        var validator = scope.ServiceProvider
            .GetRequiredService<IWorkspaceMembershipValidator>();

        Assert.Same(workspaceService, validator);

        var result = await validator.ResolveActiveWorkspaceAsync(
            userId,
            ownerWorkspaceId);

        Assert.NotNull(result);
        Assert.Equal(ownerWorkspaceId, result.Id);
        Assert.Equal("owner", result.Role);
    }
}