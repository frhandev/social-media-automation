
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public class DatabaseIntegrationTests
{
    private static PostgreSqlContainer CreateDatabase()
    {
        return new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();
    }

    [Fact]
    public async Task HealthChecks_WhenDatabaseStops()
    {
        // Arrange
        await using var postgres = CreateDatabase();

        await postgres.StartAsync();

        var connectionString =
            new NpgsqlConnectionStringBuilder(
                postgres.GetConnectionString())
            {
                Pooling = false,
                Timeout = 3
            }.ConnectionString;

        using var factory = new SocialFlowApiFactory(
            connectionString);

        using var client = factory.CreateClient();

        // PostgreSQL is running
        var readyBefore = await client.GetAsync(
            "/api/v1/health/ready");

        Assert.Equal(
            HttpStatusCode.OK,
            readyBefore.StatusCode);

        // Stop the isolated test database
        await postgres.StopAsync();

        var liveAfter = await client.GetAsync(
            "/api/v1/health/live");

        var readyAfter = await client.GetAsync(
            "/api/v1/health/ready");

        // Assert
        Assert.Equal(
            HttpStatusCode.OK,
            liveAfter.StatusCode);

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            readyAfter.StatusCode);
    }

    [Fact]
    public async Task IdentityMigration_CreatesRequiredTables()
    {
        await using var postgres = CreateDatabase();

        await postgres.StartAsync();

        using var factory = new SocialFlowApiFactory(
            postgres.GetConnectionString());

        using var scope =
            factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        // Apply migrations
        await db.Database.MigrateAsync();

        var migrations =
            await db.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            migrations,
            migration =>
                migration.EndsWith("_InitialIdentity"));

        // Inspect actual PostgreSQL tables
        await db.Database.OpenConnectionAsync();

        await using var command =
            db.Database.GetDbConnection().CreateCommand();

        command.CommandText = """
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = 'public';
            """;

        await using var reader =
            await command.ExecuteReaderAsync();

        var tables = new HashSet<string>();

        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        string[] expectedTables =
        [
            "AspNetUsers",
            "AspNetRoles",
            "AspNetUserRoles",
            "AspNetUserClaims",
            "AspNetUserLogins",
            "AspNetUserTokens",
            "AspNetRoleClaims",
            "__EFMigrationsHistory"
        ];

        foreach (var table in expectedTables)
        {
            Assert.Contains(table, tables);
        }
    }
}
