using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Media;
using SocialFlow.Application.Media.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Media;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public sealed class MediaUploadApiTests
{
    private const string Password = "ExamplePass123!";

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a3ioAAAAASUVORK5CYII="
    );

    [Fact]
    public async Task Upload_EnforcesSecurityAndPersistsValidMedia()
    {
        var root = Path.Combine(Path.GetTempPath(), $"socialflow-upload-{Guid.NewGuid():N}");

        await using var postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_media_upload_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

        await postgres.StartAsync();

        try
        {
            using var baseFactory = new SocialFlowApiFactory(postgres.GetConnectionString());

            using var factory = baseFactory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IMediaStorage>();

                    services.AddSingleton<IMediaStorage>(new LocalMediaStorage(root));
                });
            });

            using var scope = factory.Services.CreateScope();

            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            await db.Database.MigrateAsync();

            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            var ownerId = Guid.NewGuid();
            var memberId = Guid.NewGuid();

            await CreateUser(manager, ownerId, "owner-media@example.test");

            await CreateUser(manager, memberId, "member-media@example.test");

            HttpClient NewClient() =>
                factory.CreateClient(
                    new WebApplicationFactoryClientOptions
                    {
                        HandleCookies = true,
                        AllowAutoRedirect = false,
                    }
                );

            using var anonymous = NewClient();
            using var owner = NewClient();
            using var member = NewClient();

            await Login(owner, "owner-media@example.test");

            var workspaceId = await CreateWorkspace(owner);

            // 01 — Anonymous request.
            using (var response = await SendUpload(anonymous, workspaceId, Png))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

                Assert.True(response.Headers.CacheControl?.NoStore);
            }

            // 02 — Workspace not selected.
            using (var response = await SendUpload(owner, workspaceId, Png))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            await SelectWorkspace(owner, workspaceId);

            // 03 — Missing workspace header.
            using (var response = await SendUpload(owner, null, Png))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }

            // 04 — Wrong workspace identifier.
            using (var response = await SendUpload(owner, Guid.NewGuid(), Png))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            // 05 — Missing CSRF token.
            owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

            using (var response = await SendUpload(owner, workspaceId, Png))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }

            await RefreshCsrf(owner);

            // 06 — Fake media content.
            using (var response = await SendUpload(owner, workspaceId, new byte[] { 1, 2, 3 }))
            {
                Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
            }

            // 07 — Empty file.
            using (var response = await SendUpload(owner, workspaceId, Array.Empty<byte>()))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }

            // 08 — Member is not allowed to upload.
            db.WorkspaceMembers.Add(
                new WorkspaceMember
                {
                    WorkspaceId = workspaceId,
                    UserId = memberId,
                    Role = WorkspaceRole.Member,
                    JoinedAtUtc = DateTime.UtcNow,
                }
            );

            await db.SaveChangesAsync();

            await Login(member, "member-media@example.test");

            await SelectWorkspace(member, workspaceId);

            using (var response = await SendUpload(member, workspaceId, Png))
            {
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }

            // 09 — Admin is not allowed to upload either.
            await db
                .WorkspaceMembers.Where(x => x.WorkspaceId == workspaceId && x.UserId == memberId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Role, WorkspaceRole.Admin)
                );

            using (var response = await SendUpload(member, workspaceId, Png))
            {
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }

            Assert.Equal(0, await db.MediaAssets.CountAsync());
            Assert.False(Directory.Exists(root));

            // 10 — Successful upload.
            using var success = await SendUpload(owner, workspaceId, Png);

            Assert.Equal(HttpStatusCode.Created, success.StatusCode);

            Assert.True(success.Headers.CacheControl?.NoStore);

            var body = await success.Content.ReadFromJsonAsync<MediaResponse>();

            Assert.NotNull(body);

            Assert.Equal(workspaceId, body.WorkspaceId);
            Assert.Equal("photo.png", body.OriginalFileName);
            Assert.Equal("image", body.MediaType);
            Assert.Equal("image/png", body.MimeType);
            Assert.Equal(Png.Length, body.SizeBytes);

            var json = await success.Content.ReadAsStringAsync();

            Assert.DoesNotContain("storageKey", json);
            Assert.DoesNotContain("createdByUserId", json);

            var persisted = await db.MediaAssets.AsNoTracking().SingleAsync();

            Assert.Equal(body.Id, persisted.Id);
            Assert.Equal(ownerId, persisted.CreatedByUserId);
            Assert.Equal(workspaceId, persisted.WorkspaceId);

            var storagePath = Path.Combine(
                root,
                persisted.StorageKey.Replace('/', Path.DirectorySeparatorChar)
            );

            Assert.True(File.Exists(storagePath));

            Assert.Equal(Png, await File.ReadAllBytesAsync(storagePath));

            // 11 — Database failure must clean up the new file.
            // This trigger exists only in the isolated test database.
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE FUNCTION reject_media_insert()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    RAISE EXCEPTION 'Test media insert failure';
                END;
                $$;

                CREATE TRIGGER reject_media_insert_trigger
                BEFORE INSERT ON "MediaAssets"
                FOR EACH ROW
                EXECUTE FUNCTION reject_media_insert();
                """
            );

            using (var response = await SendUpload(owner, workspaceId, Png))
            {
                Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            }

            Assert.Equal(1, await db.MediaAssets.CountAsync());

            Assert.Single(Directory.GetFiles(root, "*", SearchOption.AllDirectories));

            Assert.True(File.Exists(storagePath));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static async Task CreateUser(
        UserManager<ApplicationUser> manager,
        Guid id,
        string email
    )
    {
        var result = await manager.CreateAsync(
            new ApplicationUser
            {
                Id = id,
                UserName = id.ToString("N"),
                Email = email,
                FullName = "Media Test User",
            },
            Password
        );

        Assert.True(result.Succeeded);
    }

    private static async Task RefreshCsrf(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.CsrfToken);
    }

    private static async Task Login(HttpClient client, string email)
    {
        await RefreshCsrf(client);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = Password }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await RefreshCsrf(client);
    }

    private static async Task<Guid> CreateWorkspace(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/workspaces",
            new { name = "Media Upload Test", timeZone = "Europe/Istanbul" }
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        return body.GetProperty("id").GetGuid();
    }

    private static async Task SelectWorkspace(HttpClient client, Guid workspaceId)
    {
        var current = await client.GetFromJsonAsync<JsonElement>("/api/v1/workspaces/context");

        var version = current.GetProperty("contextVersion").GetInt64();

        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/workspaces/context");

        request.Headers.Add(
            "X-Workspace-Context-Version",
            version.ToString(System.Globalization.CultureInfo.InvariantCulture)
        );

        request.Content = JsonContent.Create(new { workspaceId });

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendUpload(
        HttpClient client,
        Guid? workspaceId,
        byte[] bytes
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/media");

        if (workspaceId.HasValue)
        {
            request.Headers.Add("X-Workspace-Id", workspaceId.Value.ToString());
        }

        using var form = new MultipartFormDataContent();

        var file = new ByteArrayContent(bytes);

        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");

        form.Add(file, "file", "photo.png");

        request.Content = form;

        return await client.SendAsync(request);
    }
}
