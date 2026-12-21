using Microsoft.EntityFrameworkCore;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.Workspaces;
using Testcontainers.PostgreSql;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Workspaces;
using SocialFlow.Tests.Infrastructure;
using SocialFlow.Application.Authentication;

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

    private static IWorkspaceContextService CreateContextService(
    ApplicationDbContext db)
    {
        return new WorkspaceContextService(
            db,
            new WorkspaceService(db),
            TimeProvider.System);
    }

    private async Task<Guid> CreateTestSessionAsync(
        Guid? sessionUserId = null)
    {
        await using var db = CreateContext();

        IAuthenticationSessionService service =
            new AuthenticationSessionService(
                db,
                TimeProvider.System);

        return await service.CreateAsync(
            sessionUserId ?? userId,
            DateTime.UtcNow.AddHours(1));
    }
    [Fact]
    public async Task Context_NewSession_StartsEmpty()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = CreateContextService(db);

        var result = await service.GetAsync(
            userId,
            sessionId);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            result.Status);

        Assert.NotNull(result.Context);
        Assert.Equal(0L, result.Context.ContextVersion);
        Assert.Null(result.Context.ActiveWorkspace);
    }

    [Fact]
    public async Task Context_Select_PersistsWorkspace()
    {
        var sessionId = await CreateTestSessionAsync();

        await using (var db = CreateContext())
        {
            var result = await CreateContextService(db)
                .SelectAsync(
                    userId,
                    sessionId,
                    ownerWorkspaceId,
                    0);

            Assert.Equal(
                WorkspaceContextStatus.Success,
                result.Status);

            Assert.NotNull(result.Context);
            Assert.Equal(1L, result.Context.ContextVersion);
        }

        await using var reader = CreateContext();

        var stored = await reader.WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(ownerWorkspaceId, stored.WorkspaceId);
        Assert.Equal(1L, stored.ContextVersion);
    }

    [Fact]
    public async Task Context_Switch_IncrementsVersion()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var adminId = await db.Workspaces
            .Where(item => item.Name == "Admin Studio")
            .Select(item => item.Id)
            .SingleAsync();

        var service = CreateContextService(db);

        var first = await service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            0);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            first.Status);

        var second = await service.SelectAsync(
            userId,
            sessionId,
            adminId,
            1);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            second.Status);

        Assert.NotNull(second.Context);
        Assert.Equal(2L, second.Context.ContextVersion);

        Assert.Equal(
            adminId,
            second.Context.ActiveWorkspace!.Id);

        Assert.Equal(
            "admin",
            second.Context.ActiveWorkspace.Role);
    }

    [Fact]
    public async Task Context_RepeatedSelection_IsNoOp()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = CreateContextService(db);

        await service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            0);

        var result = await service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            1);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            result.Status);

        Assert.Equal(1L, result.Context!.ContextVersion);
    }

    [Fact]
    public async Task Context_Clear_PreservesVersionHistory()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = CreateContextService(db);

        await service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            0);

        var result = await service.ClearAsync(
            userId,
            sessionId,
            1);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            result.Status);

        Assert.Equal(2L, result.Context!.ContextVersion);
        Assert.Null(result.Context.ActiveWorkspace);

        var repeated = await service.ClearAsync(
            userId,
            sessionId,
            2);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            repeated.Status);

        Assert.Equal(
            2L,
            repeated.Context!.ContextVersion);
    }

    [Fact]
    public async Task Context_StaleVersion_ReturnsConflict()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = CreateContextService(db);

        await service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            0);

        var result = await service.ClearAsync(
            userId,
            sessionId,
            0);

        Assert.Equal(
            WorkspaceContextStatus.VersionConflict,
            result.Status);

        Assert.Null(result.Context);
    }

    [Theory]
    [InlineData("Private Studio")]
    [InlineData("Former Studio")]
    [InlineData("Disabled Studio")]
    public async Task Context_RejectsUnavailableWorkspace(
    string workspaceName)
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var workspaceId = await db.Workspaces
            .Where(item => item.Name == workspaceName)
            .Select(item => item.Id)
            .SingleAsync();

        var result = await CreateContextService(db)
            .SelectAsync(
                userId,
                sessionId,
                workspaceId,
                0);

        Assert.Equal(
            WorkspaceContextStatus.WorkspaceUnavailable,
            result.Status);

        var stored = await db.WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(0L, stored.ContextVersion);
        Assert.Null(stored.WorkspaceId);
    }

    [Fact]
    public async Task Context_Sessions_AreIsolated()
    {
        var firstSession = await CreateTestSessionAsync();
        var secondSession = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = CreateContextService(db);

        await service.SelectAsync(
            userId,
            firstSession,
            ownerWorkspaceId,
            0);

        var second = await service.GetAsync(
            userId,
            secondSession);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            second.Status);

        Assert.Equal(0L, second.Context!.ContextVersion);
        Assert.Null(second.Context.ActiveWorkspace);
    }

    [Fact]
    public async Task Context_RejectsForeignSession()
    {
        var sessionId = await CreateTestSessionAsync(
            otherUserId);

        await using var db = CreateContext();

        var result = await CreateContextService(db)
            .GetAsync(userId, sessionId);

        Assert.Equal(
            WorkspaceContextStatus.InvalidSession,
            result.Status);
    }

    [Fact]
    public async Task Context_RejectsRevokedSession()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var sessions = new AuthenticationSessionService(
            db,
            TimeProvider.System);

        await sessions.RevokeAsync(userId, sessionId);

        var result = await CreateContextService(db)
            .GetAsync(userId, sessionId);

        Assert.Equal(
            WorkspaceContextStatus.InvalidSession,
            result.Status);
    }

    [Fact]
    public async Task Context_RejectsExpiredSession()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var expiredAt = DateTime.UtcNow.AddHours(-1);
        var issuedAt = expiredAt.AddHours(-1);

        await db.AuthenticationSessions
            .Where(item => item.SessionId == sessionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    item => item.IssuedAtUtc,
                    issuedAt)
                .SetProperty(
                    item => item.ExpiresAtUtc,
                    expiredAt));

        var result = await CreateContextService(db)
            .GetAsync(userId, sessionId);

        Assert.Equal(
            WorkspaceContextStatus.InvalidSession,
            result.Status);
    }

    [Fact]
    public async Task Context_Get_HidesRevokedWorkspace()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = CreateContextService(db);

        await service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            0);

        await db.WorkspaceMembers
            .Where(item =>
                item.UserId == userId &&
                item.WorkspaceId == ownerWorkspaceId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    item => item.RevokedAtUtc,
                    (DateTime?)DateTime.UtcNow));

        var result = await service.GetAsync(
            userId,
            sessionId);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            result.Status);

        Assert.Null(result.Context!.ActiveWorkspace);
        Assert.Equal(1L, result.Context.ContextVersion);
    }

    [Fact]
    public async Task Context_ConcurrentMutations_OnlyOneWins()
    {
        var sessionId = await CreateTestSessionAsync();

        Guid adminId;

        await using (var reader = CreateContext())
        {
            adminId = await reader.Workspaces
                .Where(item => item.Name == "Admin Studio")
                .Select(item => item.Id)
                .SingleAsync();
        }

        await using var firstDb = CreateContext();
        await using var secondDb = CreateContext();

        var firstService = CreateContextService(firstDb);
        var secondService = CreateContextService(secondDb);

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        var results = await Task.WhenAll(
            firstService.SelectAsync(
                userId,
                sessionId,
                ownerWorkspaceId,
                0,
                timeout.Token),

            secondService.SelectAsync(
                userId,
                sessionId,
                adminId,
                0,
                timeout.Token));

        Assert.Single(results, result =>
            result.Status == WorkspaceContextStatus.Success);

        Assert.Single(results, result =>
            result.Status == WorkspaceContextStatus.VersionConflict);

        await using var verificationDb = CreateContext();

        var stored = await verificationDb.WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(1L, stored.ContextVersion);

        var winner = results.Single(result =>
            result.Status == WorkspaceContextStatus.Success);

        Assert.Equal(
            winner.Context!.ActiveWorkspace!.Id,
            stored.WorkspaceId);
    }

    [Fact]
    public async Task Context_MaxVersion_DoesNotOverflow()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        await db.WorkspaceContexts
            .Where(item => item.SessionId == sessionId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    item => item.ContextVersion,
                    WorkspaceContextVersion.MaxValue));

        var service = CreateContextService(db);

        var noOp = await service.ClearAsync(
            userId,
            sessionId,
            WorkspaceContextVersion.MaxValue);

        Assert.Equal(
            WorkspaceContextStatus.Success,
            noOp.Status);

        var result = await service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            WorkspaceContextVersion.MaxValue);

        Assert.Equal(
            WorkspaceContextStatus.VersionExhausted,
            result.Status);

        var stored = await db.WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(
            WorkspaceContextVersion.MaxValue,
            stored.ContextVersion);

        Assert.Null(stored.WorkspaceId);
    }

    [Fact]
    public async Task Session_Validate_AcceptsActiveSession()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = new AuthenticationSessionService(
            db,
            TimeProvider.System);

        Assert.True(await service.ValidateAsync(
            userId,
            sessionId));
    }

    [Fact]
    public async Task Session_Validate_RejectsForeignSession()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = new AuthenticationSessionService(
            db,
            TimeProvider.System);

        Assert.False(await service.ValidateAsync(
            otherUserId,
            sessionId));
    }

    [Fact]
    public async Task Session_Renew_UpdatesBothExpirations()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = new AuthenticationSessionService(
            db,
            TimeProvider.System);

        var expiration = DateTime.UtcNow.AddHours(8);

        Assert.True(await service.RenewAsync(
            userId,
            sessionId,
            expiration));

        var session = await db.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item =>
                item.SessionId == sessionId);

        var context = await db.WorkspaceContexts
            .AsNoTracking()
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(
            session.ExpiresAtUtc,
            context.ExpiresAtUtc);

        Assert.Equal(
            expiration,
            session.ExpiresAtUtc,
            TimeSpan.FromMilliseconds(1));

        Assert.Equal(0L, context.ContextVersion);
    }

    [Fact]
    public async Task Session_Renew_RejectsRevokedSession()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = new AuthenticationSessionService(
            db,
            TimeProvider.System);

        await service.RevokeAsync(userId, sessionId);

        var renewed = await service.RenewAsync(
            userId,
            sessionId,
            DateTime.UtcNow.AddHours(8));

        Assert.False(renewed);

        Assert.False(await service.ValidateAsync(
            userId,
            sessionId));
    }

    [Fact]
    public async Task Session_Renew_RejectsExpiredSession()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var expiredAt = DateTime.UtcNow.AddHours(-1);

        await db.AuthenticationSessions
            .Where(item =>
                item.SessionId == sessionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    item => item.IssuedAtUtc,
                    expiredAt.AddHours(-1))
                .SetProperty(
                    item => item.ExpiresAtUtc,
                    expiredAt));

        var service = new AuthenticationSessionService(
            db,
            TimeProvider.System);

        Assert.False(await service.RenewAsync(
            userId,
            sessionId,
            DateTime.UtcNow.AddHours(8)));
    }

    [Fact]
    public async Task Session_Renew_DoesNotShortenExpiration()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var db = CreateContext();

        var service = new AuthenticationSessionService(
            db,
            TimeProvider.System);

        var later = DateTime.UtcNow.AddHours(8);
        var earlier = DateTime.UtcNow.AddHours(4);

        Assert.True(await service.RenewAsync(
            userId,
            sessionId,
            later));

        Assert.True(await service.RenewAsync(
            userId,
            sessionId,
            earlier));

        var session = await db.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(
            later,
            session.ExpiresAtUtc,
            TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Session_ConcurrentRenewAndRevoke_RemainsRevoked()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var renewDb = CreateContext();
        await using var revokeDb = CreateContext();

        var renewService =
            new AuthenticationSessionService(
                renewDb,
                TimeProvider.System);

        var revokeService =
            new AuthenticationSessionService(
                revokeDb,
                TimeProvider.System);

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        await Task.WhenAll(
            renewService.RenewAsync(
                userId,
                sessionId,
                DateTime.UtcNow.AddHours(8),
                timeout.Token),

            revokeService.RevokeAsync(
                userId,
                sessionId,
                timeout.Token));

        await using var verificationDb = CreateContext();

        var session = await verificationDb
            .AuthenticationSessions
            .SingleAsync(item =>
                item.SessionId == sessionId);

        var context = await verificationDb
            .WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.NotNull(session.RevokedAtUtc);
        Assert.NotNull(context.RetiredAtUtc);
    }


    [Fact]
    public async Task Session_MembershipRevokedBeforeSelection_IsRejected()
    {
        var sessionId = await CreateTestSessionAsync();

        await using var writerDb = CreateContext();

        await using var transaction =
            await writerDb.Database.BeginTransactionAsync();

        await writerDb.WorkspaceMembers
            .Where(item =>
                item.UserId == userId &&
                item.WorkspaceId == ownerWorkspaceId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    item => item.RevokedAtUtc,
                    (DateTime?)DateTime.UtcNow));

        await using var selectionDb = CreateContext();

        var service = CreateContextService(selectionDb);

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        var selectionTask = service.SelectAsync(
            userId,
            sessionId,
            ownerWorkspaceId,
            0,
            timeout.Token);

        await transaction.CommitAsync(timeout.Token);

        var result = await selectionTask;

        Assert.Equal(
            WorkspaceContextStatus.WorkspaceUnavailable,
            result.Status);

        await using var verificationDb = CreateContext();

        var stored = await verificationDb.WorkspaceContexts
            .SingleAsync(item =>
                item.SessionId == sessionId);

        Assert.Equal(0L, stored.ContextVersion);
        Assert.Null(stored.WorkspaceId);
    }
}