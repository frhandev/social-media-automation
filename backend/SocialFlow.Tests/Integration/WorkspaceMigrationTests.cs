using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class WorkspaceMigrationTests
{
    private static PostgreSqlContainer CreateDatabase()
    {
        return new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_workspace_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();
    }

    private static ApplicationDbContext CreateContext(
        string connectionString)
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(connectionString)
                .Options;

        return new ApplicationDbContext(options);
    }

    private static ApplicationUser CreateUser()
    {
        return new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FullName = "Workspace Test User",
            UserName = "workspace@example.test",
            NormalizedUserName = "WORKSPACE@EXAMPLE.TEST",
            Email = "workspace@example.test",
            NormalizedEmail = "WORKSPACE@EXAMPLE.TEST",
            EmailConfirmed = true
        };
    }

    private static Workspace CreateWorkspace(Guid userId)
    {
        var now = DateTime.UtcNow;

        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            CreatedByUserId = userId,
            Name = "Test Workspace",
            TimeZone = "Europe/Istanbul",
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        workspace.Members.Add(new WorkspaceMember
        {
            WorkspaceId = workspace.Id,
            UserId = userId,
            Role = WorkspaceRole.Owner,
            JoinedAtUtc = now,
            Workspace = workspace
        });

        return workspace;
    }

    [Fact]
    public async Task Migration_PreservesExistingUsers_AndStoresWorkspace()
    {
        await using var postgres = CreateDatabase();

        await postgres.StartAsync();

        await using var db =
            CreateContext(postgres.GetConnectionString());

        // Apply only existing Identity migrations.
        await db.GetService<IMigrator>()
            .MigrateAsync(
                "20261201171830_UpdateIdentityUser");

        var user = CreateUser();

        db.Users.Add(user);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        // Upgrade to the latest workspace migration.
        await db.Database.MigrateAsync();

        Assert.True(await db.Users.AnyAsync(
            existing => existing.Id == user.Id));

        var migrations =
            await db.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            migrations,
            migration => migration.EndsWith(
                "_AddWorkspaceFoundation"));

        var workspace = CreateWorkspace(user.Id);

        db.Workspaces.Add(workspace);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        var stored = await db.Workspaces
            .Include(item => item.Members)
            .SingleAsync(item => item.Id == workspace.Id);

        Assert.Equal("Test Workspace", stored.Name);
        Assert.Equal(user.Id, stored.CreatedByUserId);
        Assert.Equal("Europe/Istanbul", stored.TimeZone);
        Assert.Equal(1L, stored.Version);
        Assert.Null(stored.DisabledAtUtc);

        var owner = Assert.Single(stored.Members);

        Assert.Equal(user.Id, owner.UserId);
        Assert.Equal(WorkspaceRole.Owner, owner.Role);
        Assert.Null(owner.RevokedAtUtc);

        // Verify the actual PostgreSQL role value.
        var storedRole = await db.Database
            .SqlQuery<string>(
                $"""
                SELECT role AS "Value"
                FROM "WorkspaceMembers"
                WHERE workspace_id = {workspace.Id}
                """)
            .SingleAsync();

        Assert.Equal("owner", storedRole);
    }

    [Fact]
    public async Task PostgreSql_EnforcesWorkspaceConstraints()
    {
        await using var postgres = CreateDatabase();

        await postgres.StartAsync();

        await using var db =
            CreateContext(postgres.GetConnectionString());

        await db.Database.MigrateAsync();

        var user = CreateUser();

        db.Users.Add(user);

        await db.SaveChangesAsync();

        var workspace = CreateWorkspace(user.Id);

        db.Workspaces.Add(workspace);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        // Reject an empty workspace name.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "Workspaces"
            SET name = ''
            WHERE id = {workspace.Id}
            """,
            PostgresErrorCodes.CheckViolation,
            "CK_Workspaces_Name_NotBlank");

        // Reject an empty timezone.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "Workspaces"
            SET timezone = ''
            WHERE id = {workspace.Id}
            """,
            PostgresErrorCodes.CheckViolation,
            "CK_Workspaces_TimeZone_NotBlank");

        // Reject an invalid version.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "Workspaces"
            SET version = 0
            WHERE id = {workspace.Id}
            """,
            PostgresErrorCodes.CheckViolation,
            "CK_Workspaces_Version_Positive");

        // Reject an unknown membership role.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "WorkspaceMembers"
            SET role = 'superadmin'
            WHERE workspace_id = {workspace.Id}
            """,
            PostgresErrorCodes.CheckViolation,
            "CK_WorkspaceMembers_Role");

        // Reject duplicate membership.
        await AssertDatabaseError(
            db,
            $"""
            INSERT INTO "WorkspaceMembers"
                (workspace_id, user_id, role, joined_at)
            VALUES
                ({workspace.Id}, {user.Id}, 'owner', NOW())
            """,
            PostgresErrorCodes.UniqueViolation);

        // Reject a nonexistent user.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "WorkspaceMembers"
            SET user_id = {Guid.NewGuid()}
            WHERE workspace_id = {workspace.Id}
            """,
            PostgresErrorCodes.ForeignKeyViolation);

        // Reject a nonexistent workspace.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "WorkspaceMembers"
            SET workspace_id = {Guid.NewGuid()}
            WHERE workspace_id = {workspace.Id}
            """,
            PostgresErrorCodes.ForeignKeyViolation);

        // Prevent deleting the referenced user.
        await AssertDatabaseError(
            db,
            $"""
    DELETE FROM "AspNetUsers"
    WHERE "Id" = {user.Id}
    """,
            PostgresErrorCodes.RestrictViolation);

        // Prevent deleting a workspace with members.
        await AssertDatabaseError(
            db,
            $"""
    DELETE FROM "Workspaces"
    WHERE id = {workspace.Id}
    """,
            PostgresErrorCodes.RestrictViolation);

        // Confirm that valid data still exists.
        Assert.Equal(1, await db.Workspaces.CountAsync());

        Assert.Equal(
            1,
            await db.WorkspaceMembers.CountAsync());

        Assert.Equal(1, await db.Users.CountAsync());
    }

    private static async Task AssertDatabaseError(
        ApplicationDbContext db,
        FormattableString sql,
        string expectedSqlState,
        string? expectedConstraint = null)
    {
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                async () =>
                {
                    await db.Database
                        .ExecuteSqlInterpolatedAsync(sql);
                });

        Assert.Equal(
            expectedSqlState,
            exception.SqlState);

        if (expectedConstraint is not null)
        {
            Assert.Equal(
                expectedConstraint,
                exception.ConstraintName);
        }
    }
}