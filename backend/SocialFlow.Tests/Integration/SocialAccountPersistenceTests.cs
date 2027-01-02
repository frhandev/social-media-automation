using Microsoft.EntityFrameworkCore;
using Npgsql;
using SocialFlow.Domain.Authentication;
using SocialFlow.Domain.SocialAccounts;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class SocialAccountPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18")
        .WithDatabase("socialflow_oauth_test")
        .WithUsername("test_user")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    private readonly Guid _userId = Guid.NewGuid();

    private readonly Guid _workspaceA = Guid.NewGuid();

    private readonly Guid _workspaceB = Guid.NewGuid();

    private readonly Guid _sessionId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        await using var db = CreateContext();

        await db.Database.MigrateAsync();

        var now = DateTime.UtcNow;

        var user = new ApplicationUser
        {
            Id = _userId,
            FullName = "OAuth Test User",
            UserName = "oauth@example.test",
            NormalizedUserName = "OAUTH@EXAMPLE.TEST",
            Email = "oauth@example.test",
            NormalizedEmail = "OAUTH@EXAMPLE.TEST",
            EmailConfirmed = true,
        };

        db.Users.Add(user);

        await db.SaveChangesAsync();

        db.Workspaces.AddRange(
            CreateWorkspace(_workspaceA, "OAuth Workspace A", now),
            CreateWorkspace(_workspaceB, "OAuth Workspace B", now)
        );

        db.AuthenticationSessions.Add(
            new AuthenticationSession
            {
                SessionId = _sessionId,
                UserId = _userId,
                IssuedAtUtc = now,
                ExpiresAtUtc = now.AddHours(1),
            }
        );

        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _database.DisposeAsync();
    }

    [Fact]
    public async Task Migration_creates_OAuth_persistence_model()
    {
        await using var db = CreateContext();

        var migrations = await db.Database.GetAppliedMigrationsAsync();

        Assert.Contains(migrations, migration =>
            migration.EndsWith("_AddYouTubeOAuthPersistence", StringComparison.Ordinal)
        );

        Assert.False(db.Database.HasPendingModelChanges());

        Assert.Equal(0, await db.SocialAccounts.CountAsync());

        Assert.Equal(0, await db.TokenCredentials.CountAsync());

        Assert.Equal(0, await db.OAuthStates.CountAsync());
    }

    [Fact]
    public async Task Account_and_credentials_survive_new_context()
    {
        var account = CreateAccount(_workspaceA);

        await using (var db = CreateContext())
        {
            db.SocialAccounts.Add(account);

            db.TokenCredentials.Add(CreateCredential(account.Id, _workspaceA));

            await db.SaveChangesAsync();
        }

        await using var verification = CreateContext();

        var storedAccount = await verification.SocialAccounts.AsNoTracking().SingleAsync();

        var storedCredential = await verification.TokenCredentials.AsNoTracking().SingleAsync();

        Assert.Equal(account.Id, storedAccount.Id);

        Assert.Equal(_workspaceA, storedAccount.WorkspaceId);

        Assert.Equal("youtube", storedAccount.Provider);

        Assert.Equal("connected", storedAccount.Status);

        Assert.Equal(account.Id, storedCredential.SocialAccountId);

        Assert.Equal(_workspaceA, storedCredential.WorkspaceId);

        Assert.Equal("synthetic-protected-access", storedCredential.ProtectedAccessToken);

        Assert.Equal("synthetic-protected-refresh", storedCredential.ProtectedRefreshToken);
    }

    [Fact]
    public async Task Duplicate_channel_in_same_workspace_is_rejected()
    {
        await using var db = CreateContext();

        db.SocialAccounts.Add(CreateAccount(_workspaceA));

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        db.SocialAccounts.Add(CreateAccount(_workspaceA));

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Same_channel_in_different_workspaces_is_allowed()
    {
        await using var db = CreateContext();

        db.SocialAccounts.AddRange(CreateAccount(_workspaceA), CreateAccount(_workspaceB));

        await db.SaveChangesAsync();

        Assert.Equal(2, await db.SocialAccounts.CountAsync());

        Assert.Equal(
            1,
            await db.SocialAccounts.CountAsync(account => account.WorkspaceId == _workspaceA)
        );

        Assert.Equal(
            1,
            await db.SocialAccounts.CountAsync(account => account.WorkspaceId == _workspaceB)
        );
    }

    [Fact]
    public async Task Credential_cannot_reference_another_workspace()
    {
        var account = CreateAccount(_workspaceA);

        await using (var db = CreateContext())
        {
            db.SocialAccounts.Add(account);

            await db.SaveChangesAsync();
        }

        await using var invalidContext = CreateContext();

        invalidContext.TokenCredentials.Add(CreateCredential(account.Id, _workspaceB));

        await AssertDatabaseErrorAsync(invalidContext, PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact]
    public async Task Account_without_existing_workspace_is_rejected()
    {
        await using var db = CreateContext();

        db.SocialAccounts.Add(CreateAccount(Guid.NewGuid()));

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact]
    public async Task Empty_refresh_credential_is_rejected()
    {
        await using var db = CreateContext();

        var account = CreateAccount(_workspaceA);

        db.SocialAccounts.Add(account);

        await db.SaveChangesAsync();

        var credential = CreateCredential(account.Id, _workspaceA);

        credential.ProtectedRefreshToken = " ";

        db.TokenCredentials.Add(credential);

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Invalid_account_status_is_rejected()
    {
        await using var db = CreateContext();

        var account = CreateAccount(_workspaceA);

        account.Status = "not_connected";

        db.SocialAccounts.Add(account);

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task State_is_bound_to_its_session_and_user()
    {
        await using var db = CreateContext();

        var state = CreateState();

        state.UserId = Guid.NewGuid();

        db.OAuthStates.Add(state);

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact]
    public async Task Duplicate_state_hash_is_rejected()
    {
        await using var db = CreateContext();

        var first = CreateState();

        db.OAuthStates.Add(first);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        var second = CreateState();

        second.StateHash = first.StateHash;

        db.OAuthStates.Add(second);

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Invalid_state_hash_is_rejected()
    {
        await using var db = CreateContext();

        var state = CreateState();

        state.StateHash = "invalid-state-format";

        db.OAuthStates.Add(state);

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task State_lifetime_over_ten_minutes_is_rejected()
    {
        await using var db = CreateContext();

        var state = CreateState();

        state.ExpiresAtUtc = state.CreatedAtUtc.AddMinutes(11);

        db.OAuthStates.Add(state);

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task State_cannot_be_consumed_after_expiration()
    {
        await using var db = CreateContext();

        var state = CreateState();

        state.ConsumedAtUtc = state.ExpiresAtUtc.AddSeconds(1);

        db.OAuthStates.Add(state);

        await AssertDatabaseErrorAsync(db, PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Concurrent_state_updates_detect_conflict()
    {
        var state = CreateState();

        await using (var setup = CreateContext())
        {
            setup.OAuthStates.Add(state);

            await setup.SaveChangesAsync();
        }

        await using var firstContext = CreateContext();

        await using var secondContext = CreateContext();

        var first = await firstContext.OAuthStates.SingleAsync();

        var second = await secondContext.OAuthStates.SingleAsync();

        first.ConsumedAtUtc = first.CreatedAtUtc.AddSeconds(1);

        second.ConsumedAtUtc = second.CreatedAtUtc.AddSeconds(2);

        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            secondContext.SaveChangesAsync()
        );
    }

    [Fact]
    public async Task Concurrent_credential_updates_detect_conflict()
    {
        var account = CreateAccount(_workspaceA);

        await using (var setup = CreateContext())
        {
            setup.SocialAccounts.Add(account);

            setup.TokenCredentials.Add(CreateCredential(account.Id, _workspaceA));

            await setup.SaveChangesAsync();
        }

        await using var firstContext = CreateContext();

        await using var secondContext = CreateContext();

        var first = await firstContext.TokenCredentials.SingleAsync();

        var second = await secondContext.TokenCredentials.SingleAsync();

        first.ProtectedAccessToken = "synthetic-update-one";

        second.ProtectedAccessToken = "synthetic-update-two";

        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            secondContext.SaveChangesAsync()
        );

        await using var verification = CreateContext();

        var stored = await verification.TokenCredentials.AsNoTracking().SingleAsync();

        Assert.Equal("synthetic-update-one", stored.ProtectedAccessToken);
    }

    [Fact]
    public async Task Deleting_account_removes_its_credentials()
    {
        var account = CreateAccount(_workspaceA);

        await using (var setup = CreateContext())
        {
            setup.SocialAccounts.Add(account);

            setup.TokenCredentials.Add(CreateCredential(account.Id, _workspaceA));

            await setup.SaveChangesAsync();
        }

        await using (var deletion = CreateContext())
        {
            var stored = await deletion.SocialAccounts.SingleAsync();

            deletion.SocialAccounts.Remove(stored);

            await deletion.SaveChangesAsync();
        }

        await using var verification = CreateContext();

        Assert.Empty(await verification.SocialAccounts.ToListAsync());

        Assert.Empty(await verification.TokenCredentials.ToListAsync());
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_database.GetConnectionString())
            .Options;

        return new ApplicationDbContext(options);
    }

    private Workspace CreateWorkspace(Guid workspaceId, string name, DateTime now)
    {
        return new Workspace
        {
            Id = workspaceId,
            CreatedByUserId = _userId,
            Name = name,
            TimeZone = "Europe/Istanbul",
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
    }

    private static SocialAccount CreateAccount(Guid workspaceId)
    {
        var now = DateTime.UtcNow;

        return new SocialAccount
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Provider = "youtube",
            ProviderAccountId = "UC1234567890abcdefghij12",
            DisplayName = "Synthetic Test Channel",
            Status = "connected",
            GrantedScopes =
                "https://www.googleapis.com/auth/youtube.readonly "
                + "https://www.googleapis.com/auth/youtube.upload",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            LastVerifiedAtUtc = now,
        };
    }

    private static TokenCredential CreateCredential(Guid accountId, Guid workspaceId)
    {
        var now = DateTime.UtcNow;

        return new TokenCredential
        {
            SocialAccountId = accountId,
            WorkspaceId = workspaceId,
            ProtectedAccessToken = "synthetic-protected-access",
            ProtectedRefreshToken = "synthetic-protected-refresh",
            AccessTokenExpiresAtUtc = now.AddHours(1),
            UpdatedAtUtc = now,
        };
    }

    private OAuthState CreateState()
    {
        var now = DateTime.UtcNow;

        return new OAuthState
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceA,
            UserId = _userId,
            SessionId = _sessionId,
            Provider = "youtube",
            StateHash = new string('A', 64),
            ProtectedCodeVerifier = "synthetic-protected-verifier",
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(10),
        };
    }

    private static async Task AssertDatabaseErrorAsync(
        ApplicationDbContext db,
        string expectedSqlState
    )
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);

        Assert.Equal(expectedSqlState, postgresException.SqlState);
    }
}
