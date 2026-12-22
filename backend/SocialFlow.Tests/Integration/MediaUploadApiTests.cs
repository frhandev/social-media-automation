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
using SocialFlow.Application.Common.DTOs;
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

    [Fact]
    public async Task ReadAndDelete_EnforcesWorkspaceSecurity()
    {
        var root = Path.Combine(Path.GetTempPath(), $"socialflow-media-read-{Guid.NewGuid():N}");

        await using var postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_media_read_test")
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

            await CreateUser(manager, ownerId, "media-read-owner@example.test");

            await CreateUser(manager, memberId, "media-read-member@example.test");

            HttpClient NewClient() =>
                factory.CreateClient(
                    new WebApplicationFactoryClientOptions
                    {
                        HandleCookies = true,
                        AllowAutoRedirect = false,
                    }
                );

            void SetWorkspace(HttpClient client, Guid workspaceId)
            {
                client.DefaultRequestHeaders.Remove("X-Workspace-Id");

                client.DefaultRequestHeaders.Add("X-Workspace-Id", workspaceId.ToString());
            }

            async Task<MediaResponse> UploadMedia(HttpClient client, Guid workspaceId)
            {
                using var response = await SendUpload(client, workspaceId, Png);

                Assert.Equal(HttpStatusCode.Created, response.StatusCode);

                var body = await response.Content.ReadFromJsonAsync<MediaResponse>();

                Assert.NotNull(body);

                return body;
            }

            async Task<HttpStatusCode> ReadStatus(HttpClient client, string path)
            {
                using var response = await client.GetAsync(path);

                return response.StatusCode;
            }

            async Task<HttpStatusCode> DeleteStatus(HttpClient client, string path)
            {
                using var response = await client.DeleteAsync(path);

                return response.StatusCode;
            }

            using var anonymous = NewClient();
            using var owner = NewClient();
            using var member = NewClient();

            await Login(owner, "media-read-owner@example.test");

            var firstWorkspace = await CreateWorkspace(owner);

            await SelectWorkspace(owner, firstWorkspace);

            var firstMedia = await UploadMedia(owner, firstWorkspace);

            var secondMedia = await UploadMedia(owner, firstWorkspace);

            var mediaPath = $"/api/v1/media/{firstMedia.Id}";

            var physicalPath = Path.Combine(
                root,
                firstWorkspace.ToString("N"),
                firstMedia.Id.ToString("N")
            );

            // 01 - Anonymous access.

            SetWorkspace(anonymous, firstWorkspace);

            Assert.Equal(HttpStatusCode.Unauthorized, await ReadStatus(anonymous, "/api/v1/media"));

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                await ReadStatus(anonymous, $"{mediaPath}/content")
            );

            // 02 - Missing workspace header.

            Assert.Equal(HttpStatusCode.BadRequest, await ReadStatus(owner, "/api/v1/media"));

            SetWorkspace(owner, firstWorkspace);

            // 03 - Listing and pagination.

            var page1 = await owner.GetFromJsonAsync<PagedResponse<MediaResponse>>(
                "/api/v1/media?page=1&pageSize=1"
            );

            var page2 = await owner.GetFromJsonAsync<PagedResponse<MediaResponse>>(
                "/api/v1/media?page=2&pageSize=1"
            );

            Assert.NotNull(page1);
            Assert.NotNull(page2);

            Assert.Single(page1.Items);
            Assert.Single(page2.Items);

            Assert.Equal(2, page1.TotalItems);
            Assert.Equal(2, page1.TotalPages);

            Assert.NotEqual(page1.Items[0].Id, page2.Items[0].Id);

            // 04 - Pagination validation.

            Assert.Equal(
                HttpStatusCode.BadRequest,
                await ReadStatus(owner, "/api/v1/media?page=0")
            );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                await ReadStatus(owner, "/api/v1/media?pageSize=101")
            );

            // 05 - Search and filtering.

            var filtered = await owner.GetFromJsonAsync<PagedResponse<MediaResponse>>(
                "/api/v1/media?type=image&search=PHOTO"
            );

            Assert.NotNull(filtered);

            Assert.Equal(2, filtered.TotalItems);

            var videos = await owner.GetFromJsonAsync<PagedResponse<MediaResponse>>(
                "/api/v1/media?type=video"
            );

            Assert.NotNull(videos);

            Assert.Empty(videos.Items);

            var literalSearch = await owner.GetFromJsonAsync<PagedResponse<MediaResponse>>(
                "/api/v1/media?search=%25"
            );

            Assert.NotNull(literalSearch);

            Assert.Empty(literalSearch.Items);

            Assert.Equal(
                HttpStatusCode.BadRequest,
                await ReadStatus(owner, "/api/v1/media?type=invalid")
            );

            // 06 - Media details.

            using (var response = await owner.GetAsync(mediaPath))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                var media = await response.Content.ReadFromJsonAsync<MediaResponse>();

                Assert.NotNull(media);

                Assert.Equal(firstMedia.Id, media.Id);
                Assert.Equal(firstWorkspace, media.WorkspaceId);

                var json = await response.Content.ReadAsStringAsync();

                Assert.DoesNotContain("storageKey", json);
                Assert.DoesNotContain("createdByUserId", json);
            }

            // 07 - Content streaming.

            using (var response = await owner.GetAsync($"{mediaPath}/content"))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);

                Assert.True(response.Headers.CacheControl?.NoStore);

                Assert.Equal(
                    "nosniff",
                    response.Headers.GetValues("X-Content-Type-Options").Single()
                );

                Assert.Equal(Png, await response.Content.ReadAsByteArrayAsync());
            }

            // 08 - HTTP range requests.

            using (var request = new HttpRequestMessage(HttpMethod.Get, $"{mediaPath}/content"))
            {
                request.Headers.Range = new RangeHeaderValue(0, 7);

                using var response = await owner.SendAsync(request);

                Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);

                Assert.Equal(Png[..8], await response.Content.ReadAsByteArrayAsync());
            }

            // 09 - Active members can read, but cannot delete.

            db.WorkspaceMembers.Add(
                new WorkspaceMember
                {
                    WorkspaceId = firstWorkspace,
                    UserId = memberId,
                    Role = WorkspaceRole.Member,
                    JoinedAtUtc = DateTime.UtcNow,
                }
            );

            await db.SaveChangesAsync();

            await Login(member, "media-read-member@example.test");

            await SelectWorkspace(member, firstWorkspace);

            SetWorkspace(member, firstWorkspace);

            Assert.Equal(HttpStatusCode.OK, await ReadStatus(member, "/api/v1/media"));

            Assert.Equal(HttpStatusCode.OK, await ReadStatus(member, mediaPath));

            Assert.Equal(HttpStatusCode.OK, await ReadStatus(member, $"{mediaPath}/content"));

            Assert.Equal(HttpStatusCode.Forbidden, await DeleteStatus(member, mediaPath));

            // 10 - Admin cannot delete either.

            await db
                .WorkspaceMembers.Where(m =>
                    m.WorkspaceId == firstWorkspace && m.UserId == memberId
                )
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(m => m.Role, WorkspaceRole.Admin)
                );

            Assert.Equal(HttpStatusCode.Forbidden, await DeleteStatus(member, mediaPath));

            // 11 - Cross-workspace access.

            var otherWorkspace = await CreateWorkspace(owner);

            await SelectWorkspace(owner, otherWorkspace);

            SetWorkspace(owner, otherWorkspace);

            var otherList = await owner.GetFromJsonAsync<PagedResponse<MediaResponse>>(
                "/api/v1/media"
            );

            Assert.NotNull(otherList);

            Assert.Empty(otherList.Items);

            Assert.Equal(HttpStatusCode.NotFound, await ReadStatus(owner, mediaPath));

            Assert.Equal(HttpStatusCode.NotFound, await ReadStatus(owner, $"{mediaPath}/content"));

            Assert.Equal(HttpStatusCode.NotFound, await DeleteStatus(owner, mediaPath));

            SetWorkspace(owner, firstWorkspace);

            Assert.Equal(HttpStatusCode.NotFound, await ReadStatus(owner, "/api/v1/media"));

            await SelectWorkspace(owner, firstWorkspace);

            // 12 - Delete requires CSRF.

            owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

            Assert.Equal(HttpStatusCode.BadRequest, await DeleteStatus(owner, mediaPath));

            await RefreshCsrf(owner);

            // 13 - A database failure must preserve physical content.

            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE FUNCTION reject_media_delete()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    RAISE EXCEPTION 'Test media delete failure';
                END;
                $$;

                CREATE TRIGGER reject_media_delete_trigger
                BEFORE DELETE ON "MediaAssets"
                FOR EACH ROW
                EXECUTE FUNCTION reject_media_delete();
                """
            );

            Assert.Equal(HttpStatusCode.InternalServerError, await DeleteStatus(owner, mediaPath));

            Assert.True(File.Exists(physicalPath));

            Assert.True(await db.MediaAssets.AnyAsync(m => m.Id == firstMedia.Id));

            await db.Database.ExecuteSqlRawAsync(
                """
                DROP TRIGGER reject_media_delete_trigger
                ON "MediaAssets";

                DROP FUNCTION reject_media_delete();
                """
            );

            // 14 - Successful deletion.

            Assert.Equal(HttpStatusCode.NoContent, await DeleteStatus(owner, mediaPath));

            Assert.False(File.Exists(physicalPath));

            Assert.False(await db.MediaAssets.AnyAsync(m => m.Id == firstMedia.Id));

            // 15 - Deleted resources cannot be accessed again.

            Assert.Equal(HttpStatusCode.NotFound, await ReadStatus(owner, mediaPath));

            Assert.Equal(HttpStatusCode.NotFound, await ReadStatus(owner, $"{mediaPath}/content"));

            Assert.Equal(HttpStatusCode.NotFound, await DeleteStatus(owner, mediaPath));

            // 16 - Missing physical files.

            var secondPhysicalPath = Path.Combine(
                root,
                firstWorkspace.ToString("N"),
                secondMedia.Id.ToString("N")
            );

            File.Delete(secondPhysicalPath);

            Assert.Equal(
                HttpStatusCode.NotFound,
                await ReadStatus(owner, $"/api/v1/media/{secondMedia.Id}/content")
            );

            Assert.Equal(
                HttpStatusCode.NoContent,
                await DeleteStatus(owner, $"/api/v1/media/{secondMedia.Id}")
            );

            Assert.Equal(0, await db.MediaAssets.CountAsync());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
