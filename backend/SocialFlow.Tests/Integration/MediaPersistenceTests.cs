using Microsoft.EntityFrameworkCore;
using Npgsql;
using SocialFlow.Domain.Media;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class MediaPersistenceTests
{
    [Fact]
    public async Task Migration_PersistsMediaAndEnforcesConstraints()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_media_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

        await postgres.StartAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(postgres.GetConnectionString())
            .Options;

        await using var db = new ApplicationDbContext(options);

        await db.Database.MigrateAsync();

        var userId = Guid.NewGuid();
        var workspaceId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        db.Users.Add(
            new ApplicationUser
            {
                Id = userId,
                UserName = userId.ToString("N"),
                FullName = "Media Test User",
            }
        );

        await db.SaveChangesAsync();

        db.Workspaces.Add(
            new Workspace
            {
                Id = workspaceId,
                CreatedByUserId = userId,
                Name = "Media Test Workspace",
                TimeZone = "Europe/Istanbul",
                Version = 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            }
        );

        await db.SaveChangesAsync();

        MediaAsset CreateAsset(Guid workspace, Guid creator)
        {
            var id = Guid.NewGuid();

            return new MediaAsset
            {
                Id = id,
                WorkspaceId = workspace,
                CreatedByUserId = creator,
                OriginalFileName = "photo.png",
                StorageKey = MediaAsset.CreateStorageKey(workspace, id),
                MediaType = MediaType.Image,
                MimeType = "image/png",
                SizeBytes = 1024,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
        }

        async Task AssertRejected(MediaAsset asset, string expectedSqlState)
        {
            db.MediaAssets.Add(asset);

            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

            var postgresError = Assert.IsType<PostgresException>(error.InnerException);

            Assert.Equal(expectedSqlState, postgresError.SqlState);

            db.ChangeTracker.Clear();
        }

        var validAsset = CreateAsset(workspaceId, userId);

        db.MediaAssets.Add(validAsset);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        var persisted = await db
            .MediaAssets.AsNoTracking()
            .SingleAsync(media => media.Id == validAsset.Id);

        Assert.Equal(workspaceId, persisted.WorkspaceId);
        Assert.Equal(userId, persisted.CreatedByUserId);
        Assert.Equal(MediaType.Image, persisted.MediaType);
        Assert.Equal(1024L, persisted.SizeBytes);
        Assert.Equal(validAsset.StorageKey, persisted.StorageKey);

        // Invalid workspace foreign key.
        await AssertRejected(CreateAsset(Guid.NewGuid(), userId), "23503");

        // Invalid user foreign key.
        await AssertRejected(CreateAsset(workspaceId, Guid.NewGuid()), "23503");

        // Empty file.
        var empty = CreateAsset(workspaceId, userId);
        empty.SizeBytes = 0;

        await AssertRejected(empty, "23514");

        // Invalid storage key.
        var invalidKey = CreateAsset(workspaceId, userId);
        invalidKey.StorageKey = "../outside";

        await AssertRejected(invalidKey, "23514");

        // Invalid media type.
        var invalidType = CreateAsset(workspaceId, userId);
        invalidType.MediaType = (MediaType)99;

        await AssertRejected(invalidType, "23514");

        Assert.Equal(1, await db.MediaAssets.CountAsync());
    }
}
