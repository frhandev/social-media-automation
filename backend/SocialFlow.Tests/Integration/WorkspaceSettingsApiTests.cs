using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Tests.Integration;

public sealed partial class WorkspaceContextApiTests
{
    private static string SettingsEndpoint(Guid id)
    {
        return $"/api/v1/workspaces/{id}";
    }

    private static async Task<HttpResponseMessage>
        SendSettingsAsync(
            HttpClient client,
            Guid id,
            HttpMethod method,
            object? body = null,
            string? revision = null,
            Guid? headerId = null,
            bool includeWorkspaceHeader = true)
    {
        using var request = new HttpRequestMessage(
            method,
            SettingsEndpoint(id));

        if (includeWorkspaceHeader)
        {
            request.Headers.Add(
                "X-Workspace-Id",
                (headerId ?? id).ToString());
        }

        if (revision is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "If-Match",
                revision);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    private static async Task<JsonElement>
        AssertSettingsAsync(
            HttpResponseMessage response,
            Guid id,
            string name,
            string timeZone,
            string role,
            long version)
    {
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.True(
            response.Headers.CacheControl?.NoStore);

        Assert.Equal(
            $"\"rev-{version}\"",
            response.Headers.ETag?.Tag);

        var body = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            id,
            body.GetProperty("id").GetGuid());

        Assert.Equal(
            name,
            body.GetProperty("name").GetString());

        Assert.Equal(
            timeZone,
            body.GetProperty("timeZone").GetString());

        Assert.Equal(
            role,
            body.GetProperty("currentUserRole").GetString());

        Assert.Equal(
            version,
            body.GetProperty("version").GetInt64());

        return body;
    }

    private async Task AddSettingsMembershipAsync(
        Guid workspaceId,
        WorkspaceRole role)
    {
        using var scope =
            factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var otherUser = await db.Users.SingleAsync(
            user => user.Email == OtherEmail);

        db.WorkspaceMembers.Add(
            new WorkspaceMember
            {
                WorkspaceId = workspaceId,
                UserId = otherUser.Id,
                Role = role,
                JoinedAtUtc = DateTime.UtcNow
            });

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Settings_OwnerCanReadAndUpdate()
    {
        using var client = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            client,
            "Original");

        using var selection =
            await SelectAsync(client, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using var initial = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Get);

        var initialBody = await AssertSettingsAsync(
            initial,
            id,
            "Original",
            "Europe/Istanbul",
            "owner",
            1);

        using var update = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Patch,
            new
            {
                name = " Updated Workspace ",
                timeZone = "Europe/London"
            },
            "\"rev-1\"");

        var updatedBody = await AssertSettingsAsync(
            update,
            id,
            "Updated Workspace",
            "Europe/London",
            "owner",
            2);

        Assert.Equal(
            initialBody.GetProperty("createdAtUtc")
                .GetDateTime(),
            updatedBody.GetProperty("createdAtUtc")
                .GetDateTime());

        using var persisted = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Get);

        await AssertSettingsAsync(
            persisted,
            id,
            "Updated Workspace",
            "Europe/London",
            "owner",
            2);

        // Context reads must return the updated name
        // without changing the selection version.

        using var context =
            await client.GetAsync(
                "/api/v1/workspaces/context");

        Assert.Equal(
            HttpStatusCode.OK,
            context.StatusCode);

        var contextBody = await context.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            1L,
            contextBody
                .GetProperty("contextVersion")
                .GetInt64());

        var activeWorkspace =
            contextBody.GetProperty("activeWorkspace");

        Assert.Equal(
            id,
            activeWorkspace
                .GetProperty("id")
                .GetGuid());

        Assert.Equal(
            "Updated Workspace",
            activeWorkspace
                .GetProperty("name")
                .GetString());

        // Time zone persistence is verified by AssertSettingsAsync above.
    }

    [Fact]
    public async Task Settings_PartialUpdateAndNoOp()
    {
        using var client = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            client,
            "Original");

        using var selection =
            await SelectAsync(client, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using var update = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Patch,
            new { name = "New Name" },
            "\"rev-1\"");

        await AssertSettingsAsync(
            update,
            id,
            "New Name",
            "Europe/Istanbul",
            "owner",
            2);

        using var noOp = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Patch,
            new { name = " New Name " },
            "\"rev-2\"");

        await AssertSettingsAsync(
            noOp,
            id,
            "New Name",
            "Europe/Istanbul",
            "owner",
            2);

        using var timeZoneUpdate =
            await SendSettingsAsync(
                client,
                id,
                HttpMethod.Patch,
                new { timeZone = "UTC" },
                "\"rev-2\"");

        await AssertSettingsAsync(
            timeZoneUpdate,
            id,
            "New Name",
            "UTC",
            "owner",
            3);
    }

    [Theory]
    [InlineData(WorkspaceRole.Admin, "admin")]
    [InlineData(WorkspaceRole.Member, "member")]
    public async Task Settings_NonOwnerCanReadButCannotUpdate(
        WorkspaceRole role,
        string expectedRole)
    {
        using var owner = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            owner,
            "Shared Workspace");

        await AddSettingsMembershipAsync(id, role);

        using var member =
            await SignInAsync(OtherEmail);

        using var selection =
            await SelectAsync(member, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using var read = await SendSettingsAsync(
            member,
            id,
            HttpMethod.Get);

        await AssertSettingsAsync(
            read,
            id,
            "Shared Workspace",
            "Europe/Istanbul",
            expectedRole,
            1);

        using var update = await SendSettingsAsync(
            member,
            id,
            HttpMethod.Patch,
            new { name = "Unauthorized Update" },
            "\"rev-1\"");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            update.StatusCode);

        using var unchanged =
            await SendSettingsAsync(
                member,
                id,
                HttpMethod.Get);

        await AssertSettingsAsync(
            unchanged,
            id,
            "Shared Workspace",
            "Europe/Istanbul",
            expectedRole,
            1);
    }

    [Fact]
    public async Task Settings_AnonymousIsRejected()
    {
        using var client = CreateClient();

        var id = Guid.NewGuid();

        using var read = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Get);

        using var update = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Patch,
            new { name = "Unauthorized" },
            "\"rev-1\"");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            read.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            update.StatusCode);
    }

    [Fact]
    public async Task Settings_ForeignOrInactiveWorkspaceIsRejected()
    {
        using var owner = await SignInAsync();

        var activeId = await CreateWorkspaceAsync(
            owner,
            "Active Workspace");

        var inactiveId = await CreateWorkspaceAsync(
            owner,
            "Inactive Workspace");

        using var selection =
            await SelectAsync(owner, activeId, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using var other =
            await SignInAsync(OtherEmail);

        var foreignId = await CreateWorkspaceAsync(
            other,
            "Foreign Workspace");

        foreach (var targetId in new[]
        {
            inactiveId,
            foreignId,
            Guid.NewGuid()
        })
        {
            using var read =
                await SendSettingsAsync(
                    owner,
                    targetId,
                    HttpMethod.Get);

            using var update =
                await SendSettingsAsync(
                    owner,
                    targetId,
                    HttpMethod.Patch,
                    new { name = "Forbidden Update" },
                    "\"rev-1\"");

            Assert.Equal(
                HttpStatusCode.NotFound,
                read.StatusCode);

            Assert.Equal(
                HttpStatusCode.NotFound,
                update.StatusCode);
        }

        using var mismatch = await SendSettingsAsync(
            owner,
            activeId,
            HttpMethod.Patch,
            new { name = "Mismatched Header" },
            "\"rev-1\"",
            headerId: foreignId);

        Assert.Equal(
            HttpStatusCode.NotFound,
            mismatch.StatusCode);

        using var current = await SendSettingsAsync(
            owner,
            activeId,
            HttpMethod.Get);

        await AssertSettingsAsync(
            current,
            activeId,
            "Active Workspace",
            "Europe/Istanbul",
            "owner",
            1);
    }

    [Fact]
    public async Task Settings_RevokedMembershipIsRejected()
    {
        using var owner = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            owner,
            "Revoked Membership");

        await AddSettingsMembershipAsync(
            id,
            WorkspaceRole.Member);

        using var member =
            await SignInAsync(OtherEmail);

        using var selection =
            await SelectAsync(member, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using (var scope =
            factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var otherUser = await db.Users.SingleAsync(
                user => user.Email == OtherEmail);

            var membership =
                await db.WorkspaceMembers.SingleAsync(
                    item =>
                        item.WorkspaceId == id &&
                        item.UserId == otherUser.Id);

            membership.RevokedAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync();
        }

        using var read = await SendSettingsAsync(
            member,
            id,
            HttpMethod.Get);

        using var update = await SendSettingsAsync(
            member,
            id,
            HttpMethod.Patch,
            new { name = "Rejected" },
            "\"rev-1\"");

        Assert.Equal(
            HttpStatusCode.NotFound,
            read.StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            update.StatusCode);
    }

    [Fact]
    public async Task Settings_DisabledWorkspaceIsRejected()
    {
        using var client = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            client,
            "Disabled Workspace");

        using var selection =
            await SelectAsync(client, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using (var scope =
            factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var workspace = await db.Workspaces
                .SingleAsync(item => item.Id == id);

            workspace.DisabledAtUtc = DateTime.UtcNow;

            await db.SaveChangesAsync();
        }

        using var read = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Get);

        using var update = await SendSettingsAsync(
            client,
            id,
            HttpMethod.Patch,
            new { name = "Rejected" },
            "\"rev-1\"");

        Assert.Equal(
            HttpStatusCode.NotFound,
            read.StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            update.StatusCode);
    }

    [Fact]
    public async Task Settings_InvalidBodiesAreRejected()
    {
        using var client = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            client,
            "Original");

        using var selection =
            await SelectAsync(client, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        object[] invalidBodies =
        [
            new { },
            new { name = "" },
            new { name = "   " },
            new { name = (string?)null },
            new { name = "Test\0Name" },
            new { name = new string('a', 121) },
            new { timeZone = "" },
            new { timeZone = (string?)null },
            new { timeZone = "Invalid/TimeZone" },
            new { timeZone = new string('a', 65) },
            new { name = "Valid", role = "owner" },
            new { name = "Valid", version = 100 }
        ];

        foreach (var body in invalidBodies)
        {
            using var response =
                await SendSettingsAsync(
                    client,
                    id,
                    HttpMethod.Patch,
                    body,
                    "\"rev-1\"");

            Assert.Equal(
                HttpStatusCode.BadRequest,
                response.StatusCode);
        }

        using var unchanged =
            await SendSettingsAsync(
                client,
                id,
                HttpMethod.Get);

        await AssertSettingsAsync(
            unchanged,
            id,
            "Original",
            "Europe/Istanbul",
            "owner",
            1);
    }

    [Fact]
    public async Task Settings_RequiredHeadersAndCsrf()
    {
        using var client = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            client,
            "Protected Workspace");

        using var selection =
            await SelectAsync(client, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using var missingScope =
            await SendSettingsAsync(
                client,
                id,
                HttpMethod.Get,
                includeWorkspaceHeader: false);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            missingScope.StatusCode);

        using var missingVersion =
            await SendSettingsAsync(
                client,
                id,
                HttpMethod.Patch,
                new { name = "Changed" });

        Assert.Equal(
            (HttpStatusCode)428,
            missingVersion.StatusCode);

        foreach (var revision in new[]
        {
            "invalid",
            "\"rev-0\"",
            "\"rev--1\"",
            "W/\"rev-1\"",
            "*",
            "\"rev-9007199254740992\""
        })
        {
            using var invalidVersion =
                await SendSettingsAsync(
                    client,
                    id,
                    HttpMethod.Patch,
                    new { name = "Changed" },
                    revision);

            Assert.Equal(
                HttpStatusCode.BadRequest,
                invalidVersion.StatusCode);
        }

        client.DefaultRequestHeaders.Remove(
            "X-CSRF-TOKEN");

        using var missingCsrf =
            await SendSettingsAsync(
                client,
                id,
                HttpMethod.Patch,
                new { name = "Changed" },
                "\"rev-1\"");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            missingCsrf.StatusCode);

        using var unchanged =
            await SendSettingsAsync(
                client,
                id,
                HttpMethod.Get);

        await AssertSettingsAsync(
            unchanged,
            id,
            "Protected Workspace",
            "Europe/Istanbul",
            "owner",
            1);
    }

    [Fact]
    public async Task Settings_ConcurrentUpdatesRejectStaleVersion()
    {
        using var first = await SignInAsync();

        using var second = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            first,
            "Original");

        using var firstSelection =
            await SelectAsync(first, id, "0");

        using var secondSelection =
            await SelectAsync(second, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            firstSelection.StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            secondSelection.StatusCode);

        var results = await Task.WhenAll(
            SendSettingsAsync(
                first,
                id,
                HttpMethod.Patch,
                new { name = "First Update" },
                "\"rev-1\""),

            SendSettingsAsync(
                second,
                id,
                HttpMethod.Patch,
                new { name = "Second Update" },
                "\"rev-1\""));

        try
        {
            var winner = Assert.Single(
                results,
                response => response.StatusCode ==
                    HttpStatusCode.OK);

            Assert.Single(
                results,
                response => response.StatusCode ==
                    HttpStatusCode.PreconditionFailed);

            var winningBody = await winner.Content
                .ReadFromJsonAsync<JsonElement>();

            var winningName = winningBody
                .GetProperty("name")
                .GetString()!;

            using var persisted =
                await SendSettingsAsync(
                    first,
                    id,
                    HttpMethod.Get);

            await AssertSettingsAsync(
                persisted,
                id,
                winningName,
                "Europe/Istanbul",
                "owner",
                2);

            using var staleNoOp =
                await SendSettingsAsync(
                    second,
                    id,
                    HttpMethod.Patch,
                    new { name = winningName },
                    "\"rev-1\"");

            Assert.Equal(
                HttpStatusCode.PreconditionFailed,
                staleNoOp.StatusCode);
        }
        finally
        {
            foreach (var response in results)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Settings_RevokedSessionIsRejected()
    {
        using var client = await SignInAsync();

        var id = await CreateWorkspaceAsync(
            client,
            "Session Workspace");

        using var selection =
            await SelectAsync(client, id, "0");

        Assert.Equal(
            HttpStatusCode.OK,
            selection.StatusCode);

        using (var scope =
            factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var user = await db.Users.SingleAsync(
                item => item.Email == Email);

            var sessions = await db.AuthenticationSessions
                .Where(session =>
                    session.UserId == user.Id &&
                    session.RevokedAtUtc == null)
                .ToListAsync();

            Assert.NotEmpty(sessions);

            foreach (var session in sessions)
            {
                session.RevokedAtUtc = DateTime.UtcNow;
            }

            await db.SaveChangesAsync();
        }

        using var response =
            await SendSettingsAsync(
                client,
                id,
                HttpMethod.Get);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}