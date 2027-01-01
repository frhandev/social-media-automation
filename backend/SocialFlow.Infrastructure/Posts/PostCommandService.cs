using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using SocialFlow.Application.Media;
using SocialFlow.Application.Posts;
using SocialFlow.Application.Posts.Contracts;
using SocialFlow.Domain.Posts;
using SocialFlow.Infrastructure.Media;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Posts;

public sealed class PostCommandService(
    ApplicationDbContext db,
    TimeProvider clock,
    ILogger<PostCommandService> logger
) : IPostCommandService
{
    public async Task<PostCommandResult<PostDetailsResponse>> CreateAsync(
        PostRequestContext context,
        CreatePostRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var validationError = PostContentValidator.Validate(request);

        if (validationError is not null)
        {
            return new(PostCommandStatus.InvalidInput, Error: validationError);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, cancellationToken);

        if (access != PostCommandStatus.Success)
        {
            return new(access);
        }

        if (request.MediaAssetId is Guid mediaId)
        {
            var mediaExists = await db
                .MediaAssets.AsNoTracking()
                .AnyAsync(
                    media => media.Id == mediaId && media.WorkspaceId == context.WorkspaceId,
                    cancellationToken
                );

            if (!mediaExists)
            {
                return new(PostCommandStatus.NotFound, Error: "The selected media is unavailable.");
            }
        }

        var now = clock.GetUtcNow().UtcDateTime;

        var postId = Guid.NewGuid();

        var post = new Post
        {
            Id = postId,
            WorkspaceId = context.WorkspaceId,
            CreatedByUserId = context.UserId,

            MediaAssetId = request.MediaAssetId,

            Title = request.Title.Trim(),

            Description = PostContentValidator.NormalizeOptionalText(request.Description),

            WorkflowStatus = PostWorkflowStatus.Draft,

            Version = 1,

            CreatedAtUtc = now,

            UpdatedAtUtc = now,

            PlatformContents = request
                .PlatformContents.Select(content => new PostPlatformContent
                {
                    Id = Guid.NewGuid(),

                    WorkspaceId = context.WorkspaceId,

                    PostId = postId,

                    Platform = ToPlatform(content.Platform),

                    Title = PostContentValidator.NormalizeOptionalText(content.Title),

                    Body = content.Body.Trim(),

                    Tags = content.Tags.Select(PostContentValidator.NormalizeTag).ToArray(),

                    CallToAction = PostContentValidator.NormalizeOptionalText(content.CallToAction),

                    CreatedAtUtc = now,

                    UpdatedAtUtc = now,
                })
                .ToList(),
        };

        db.Posts.Add(post);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException postgres
                && postgres.SqlState == PostgresErrorCodes.ForeignKeyViolation
                && postgres.ConstraintName == "FK_Posts_MediaAssets_workspace_id_media_asset_id"
            )
        {
            await transaction.RollbackAsync(CancellationToken.None);

            foreach (var content in post.PlatformContents)
            {
                db.Entry(content).State = EntityState.Detached;
            }

            db.Entry(post).State = EntityState.Detached;

            return new(PostCommandStatus.NotFound, Error: "The selected media is unavailable.");
        }

        var response = ToResponse(post);

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Post creation commit outcome is uncertain. "
                    + "Workspace: {WorkspaceId}, Post: {PostId}.",
                context.WorkspaceId,
                post.Id
            );

            throw;
        }

        return new(PostCommandStatus.Success, response);
    }

    private async Task<PostCommandStatus> ValidateAccessAsync(
        PostRequestContext context,
        CancellationToken cancellationToken
    )
    {
        var status = await MediaWorkspaceAccess.ValidateAsync(
            db,
            clock,
            context.UserId,
            context.SessionId,
            context.WorkspaceId,
            requireOwner: true,
            cancellationToken
        );

        return status switch
        {
            MediaUploadStatus.Success => PostCommandStatus.Success,

            MediaUploadStatus.InvalidInput => PostCommandStatus.InvalidInput,

            MediaUploadStatus.InvalidSession => PostCommandStatus.InvalidSession,

            MediaUploadStatus.WorkspaceUnavailable => PostCommandStatus.WorkspaceUnavailable,

            MediaUploadStatus.Forbidden => PostCommandStatus.Forbidden,

            _ => throw new InvalidOperationException("Unexpected post access result."),
        };
    }

    private static PostPlatform ToPlatform(string platform)
    {
        return platform switch
        {
            "youtube" => PostPlatform.YouTube,

            "tiktok" => PostPlatform.TikTok,

            "instagram" => PostPlatform.Instagram,

            _ => throw new InvalidOperationException("Unsupported post platform."),
        };
    }

    private static string ToPlatformValue(PostPlatform platform)
    {
        return platform switch
        {
            PostPlatform.YouTube => "youtube",

            PostPlatform.TikTok => "tiktok",

            PostPlatform.Instagram => "instagram",

            _ => throw new InvalidOperationException("Unsupported post platform."),
        };
    }

    private static PostDetailsResponse ToResponse(Post post)
    {
        var contents = post
            .PlatformContents.OrderBy(content => content.Platform)
            .Select(content => new PostPlatformContentResponse(
                ToPlatformValue(content.Platform),
                content.Title,
                content.Body,
                content.Tags,
                content.CallToAction
            ))
            .ToList();

        return new PostDetailsResponse(
            post.Id,
            post.WorkspaceId,
            post.CreatedByUserId,
            post.Title,
            post.Description,
            post.MediaAssetId,
            "draft",
            contents,
            post.Version,
            post.CreatedAtUtc,
            post.UpdatedAtUtc
        );
    }
}
