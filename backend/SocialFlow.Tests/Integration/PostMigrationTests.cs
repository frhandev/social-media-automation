using Microsoft.EntityFrameworkCore;
using Npgsql;
using SocialFlow.Domain.Media;
using SocialFlow.Domain.Posts;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class PostMigrationTests
{
    private static PostgreSqlContainer CreateDatabase()
    {
        return new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_posts_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();
    }

    private static ApplicationDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ApplicationDbContext(options);
    }

    private static ApplicationUser CreateUser()
    {
        return new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FullName = "Post Test User",
            UserName = "posts@example.test",
            NormalizedUserName = "POSTS@EXAMPLE.TEST",
            Email = "posts@example.test",
            NormalizedEmail = "POSTS@EXAMPLE.TEST",
            EmailConfirmed = true,
        };
    }

    private static Workspace CreateWorkspace(Guid userId, string name)
    {
        var now = DateTime.UtcNow;

        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            CreatedByUserId = userId,
            Name = name,
            TimeZone = "Europe/Istanbul",
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        workspace.Members.Add(
            new WorkspaceMember
            {
                WorkspaceId = workspace.Id,
                UserId = userId,
                Role = WorkspaceRole.Owner,
                JoinedAtUtc = now,
                Workspace = workspace,
            }
        );

        return workspace;
    }

    private static MediaAsset CreateMedia(Guid workspaceId, Guid userId)
    {
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;

        return new MediaAsset
        {
            Id = id,
            WorkspaceId = workspaceId,
            CreatedByUserId = userId,
            OriginalFileName = "test-image.png",
            StorageKey = MediaAsset.CreateStorageKey(workspaceId, id),
            MediaType = MediaType.Image,
            MimeType = "image/png",
            SizeBytes = 1024,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
    }

    private static Post CreatePost(Guid workspaceId, Guid userId, Guid? mediaId = null)
    {
        var now = DateTime.UtcNow;

        return new Post
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            CreatedByUserId = userId,
            MediaAssetId = mediaId,
            Title = "Test Post",
            Description = "Post foundation test.",
            WorkflowStatus = PostWorkflowStatus.Draft,
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
    }

    private static PostPlatformContent CreateContent(Post post)
    {
        var now = DateTime.UtcNow;

        return new PostPlatformContent
        {
            Id = Guid.NewGuid(),
            WorkspaceId = post.WorkspaceId,
            PostId = post.Id,
            Platform = PostPlatform.Instagram,
            Title = "Instagram Title",
            Body = "Test content.",
            Tags = ["SocialFlow", "Testing"],
            CallToAction = "Learn more",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
    }

    [Fact]
    public async Task Migration_StoresPostsAndPlatformContent()
    {
        await using var postgres = CreateDatabase();

        await postgres.StartAsync();

        await using var db = CreateContext(postgres.GetConnectionString());

        await db.Database.MigrateAsync();

        var migrations = await db.Database.GetAppliedMigrationsAsync();

        Assert.Contains(migrations, migration => migration.EndsWith("_AddPostManagement"));

        var user = CreateUser();

        db.Users.Add(user);

        await db.SaveChangesAsync();

        var workspace = CreateWorkspace(user.Id, "Post Workspace");

        db.Workspaces.Add(workspace);

        await db.SaveChangesAsync();

        var media = CreateMedia(workspace.Id, user.Id);

        db.MediaAssets.Add(media);

        await db.SaveChangesAsync();

        var post = CreatePost(workspace.Id, user.Id, media.Id);

        post.PlatformContents.Add(CreateContent(post));

        db.Posts.Add(post);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        var stored = await db
            .Posts.Include(item => item.PlatformContents)
            .SingleAsync(item => item.Id == post.Id);

        Assert.Equal(workspace.Id, stored.WorkspaceId);
        Assert.Equal(user.Id, stored.CreatedByUserId);
        Assert.Equal(media.Id, stored.MediaAssetId);
        Assert.Equal("Test Post", stored.Title);
        Assert.Equal(PostWorkflowStatus.Draft, stored.WorkflowStatus);
        Assert.Equal(1L, stored.Version);

        var content = Assert.Single(stored.PlatformContents);

        Assert.Equal(PostPlatform.Instagram, content.Platform);

        Assert.Equal("Test content.", content.Body);

        Assert.Equal(new[] { "SocialFlow", "Testing" }, content.Tags);

        var storedStatus = await db
            .Database.SqlQuery<string>(
                $"""
                SELECT workflow_status AS "Value"
                FROM "Posts"
                WHERE id = {post.Id}
                """
            )
            .SingleAsync();

        Assert.Equal("draft", storedStatus);
    }

    [Fact]
    public async Task PostgreSql_EnforcesPostConstraints()
    {
        await using var postgres = CreateDatabase();

        await postgres.StartAsync();

        await using var db = CreateContext(postgres.GetConnectionString());

        await db.Database.MigrateAsync();

        var user = CreateUser();

        db.Users.Add(user);

        await db.SaveChangesAsync();

        var workspaceA = CreateWorkspace(user.Id, "Workspace A");

        var workspaceB = CreateWorkspace(user.Id, "Workspace B");

        db.Workspaces.AddRange(workspaceA, workspaceB);

        await db.SaveChangesAsync();

        var media = CreateMedia(workspaceA.Id, user.Id);

        db.MediaAssets.Add(media);

        await db.SaveChangesAsync();

        var post = CreatePost(workspaceA.Id, user.Id, media.Id);

        var content = CreateContent(post);

        post.PlatformContents.Add(content);

        db.Posts.Add(post);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        // Reject blank post titles.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "Posts"
            SET title = ''
            WHERE id = {post.Id}
            """,
            PostgresErrorCodes.CheckViolation
        );

        // Reject unknown workflow states.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "Posts"
            SET workflow_status = 'unknown'
            WHERE id = {post.Id}
            """,
            PostgresErrorCodes.CheckViolation
        );

        // Reject invalid versions.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "Posts"
            SET version = 0
            WHERE id = {post.Id}
            """,
            PostgresErrorCodes.CheckViolation
        );

        // Reject cross-workspace media references.
        await AssertDatabaseError(
            db,
            $"""
            INSERT INTO "Posts" (
                id,
                workspace_id,
                created_by_user_id,
                media_asset_id,
                title,
                workflow_status,
                version,
                created_at,
                updated_at
            )
            VALUES (
                {Guid.NewGuid()},
                {workspaceB.Id},
                {user.Id},
                {media.Id},
                'Invalid Post',
                'draft',
                1,
                NOW(),
                NOW()
            )
            """,
            PostgresErrorCodes.ForeignKeyViolation
        );

        // Reject cross-workspace platform content.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "PostPlatformContents"
            SET workspace_id = {workspaceB.Id}
            WHERE id = {content.Id}
            """,
            PostgresErrorCodes.ForeignKeyViolation
        );

        // Reject unsupported platforms.
        await AssertDatabaseError(
            db,
            $"""
            UPDATE "PostPlatformContents"
            SET platform = 'unsupported'
            WHERE id = {content.Id}
            """,
            PostgresErrorCodes.CheckViolation
        );

        // Reject duplicate platform content.
        await AssertDatabaseError(
            db,
            $"""
            INSERT INTO "PostPlatformContents" (
                id,
                workspace_id,
                post_id,
                platform,
                body,
                tags,
                created_at,
                updated_at
            )
            VALUES (
                {Guid.NewGuid()},
                {workspaceA.Id},
                {post.Id},
                'instagram',
                'Duplicate content',
                ARRAY[]::text[],
                NOW(),
                NOW()
            )
            """,
            PostgresErrorCodes.UniqueViolation
        );

        // Reject deletion of linked media.
        var deleteError = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                DELETE FROM "MediaAssets"
                WHERE id = {media.Id}
                """
            );
        });

        Assert.Contains(
            deleteError.SqlState,
            new[] { PostgresErrorCodes.ForeignKeyViolation, PostgresErrorCodes.RestrictViolation }
        );

        // Confirm that valid records remain.
        Assert.Equal(1, await db.Posts.CountAsync());

        Assert.Equal(1, await db.PostPlatformContents.CountAsync());

        Assert.Equal(1, await db.MediaAssets.CountAsync());

        // Deleting a post cascades to its content.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DELETE FROM "Posts"
            WHERE id = {post.Id}
            """
        );

        Assert.Equal(0, await db.Posts.CountAsync());

        Assert.Equal(0, await db.PostPlatformContents.CountAsync());

        // The original media must remain.
        Assert.Equal(1, await db.MediaAssets.CountAsync());

        // Unlinked media can now be deleted.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DELETE FROM "MediaAssets"
            WHERE id = {media.Id}
            """
        );

        Assert.Equal(0, await db.MediaAssets.CountAsync());
    }

    private static async Task AssertDatabaseError(
        ApplicationDbContext db,
        FormattableString sql,
        string expectedSqlState
    )
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync(sql);
        });

        Assert.Equal(expectedSqlState, exception.SqlState);
    }
}
