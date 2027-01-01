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

        if (!await MediaExistsAsync(context.WorkspaceId, request.MediaAssetId, cancellationToken))
        {
            return new(PostCommandStatus.NotFound, Error: "The selected media is unavailable.");
        }

        var now = clock.GetUtcNow().UtcDateTime;

        var post = new Post
        {
            Id = Guid.NewGuid(),
            WorkspaceId = context.WorkspaceId,
            CreatedByUserId = context.UserId,
            WorkflowStatus = PostWorkflowStatus.Draft,
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        ApplyPostFields(post, request, now);

        foreach (var content in request.PlatformContents)
        {
            post.PlatformContents.Add(CreatePlatformContent(post, content, now));
        }

        db.Posts.Add(post);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsMediaForeignKeyViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);

            db.ChangeTracker.Clear();

            return new(PostCommandStatus.NotFound, Error: "The selected media is unavailable.");
        }

        var response = ToResponse(post);

        cancellationToken.ThrowIfCancellationRequested();

        await CommitAsync(transaction, context.WorkspaceId, post.Id, "creation");

        return new(PostCommandStatus.Success, response);
    }

    public async Task<PostCommandResult<PostDetailsResponse>> UpdateAsync(
        PostRequestContext context,
        Guid postId,
        UpdatePostRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (postId == Guid.Empty || request is null || request.Version < 1)
        {
            return new(
                PostCommandStatus.InvalidInput,
                Error: "Invalid post identifier or version."
            );
        }

        var contentRequest = new CreatePostRequest
        {
            Title = request.Title,
            Description = request.Description,
            MediaAssetId = request.MediaAssetId,
            PlatformContents = request.PlatformContents,
        };

        var validationError = PostContentValidator.Validate(contentRequest);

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

        var post = await db
            .Posts.Include(item => item.PlatformContents)
            .SingleOrDefaultAsync(
                item => item.Id == postId && item.WorkspaceId == context.WorkspaceId,
                cancellationToken
            );

        if (post is null)
        {
            return new(PostCommandStatus.NotFound);
        }

        if (post.WorkflowStatus != PostWorkflowStatus.Draft)
        {
            return new(PostCommandStatus.Conflict, Error: "Only draft posts can be updated.");
        }

        if (post.Version != request.Version)
        {
            return new(
                PostCommandStatus.Conflict,
                Error: "The post has changed. Reload it before editing."
            );
        }

        if (post.Version == long.MaxValue)
        {
            return new(
                PostCommandStatus.Conflict,
                Error: "The post version limit has been reached."
            );
        }

        if (!await MediaExistsAsync(context.WorkspaceId, request.MediaAssetId, cancellationToken))
        {
            return new(PostCommandStatus.NotFound, Error: "The selected media is unavailable.");
        }

        var now = clock.GetUtcNow().UtcDateTime;

        ApplyPostFields(post, contentRequest, now);

        SynchronizePlatformContents(post, contentRequest.PlatformContents, now);

        post.Version++;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);

            db.ChangeTracker.Clear();

            return new(
                PostCommandStatus.Conflict,
                Error: "The post has changed. Reload it before editing."
            );
        }
        catch (DbUpdateException exception) when (IsMediaForeignKeyViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);

            db.ChangeTracker.Clear();

            return new(PostCommandStatus.NotFound, Error: "The selected media is unavailable.");
        }

        var response = ToResponse(post);

        cancellationToken.ThrowIfCancellationRequested();

        await CommitAsync(transaction, context.WorkspaceId, post.Id, "update");

        return new(PostCommandStatus.Success, response);
    }

    public async Task<PostCommandResult<DeletePostResponse>> DeleteAsync(
        PostRequestContext context,
        Guid postId,
        long version,
        CancellationToken cancellationToken = default
    )
    {
        if (postId == Guid.Empty || version < 1)
        {
            return new(
                PostCommandStatus.InvalidInput,
                Error: "Invalid post identifier or version."
            );
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, cancellationToken);

        if (access != PostCommandStatus.Success)
        {
            return new(access);
        }

        var post = await db.Posts.SingleOrDefaultAsync(
            item => item.Id == postId && item.WorkspaceId == context.WorkspaceId,
            cancellationToken
        );

        if (post is null)
        {
            return new(PostCommandStatus.NotFound);
        }

        if (post.WorkflowStatus != PostWorkflowStatus.Draft)
        {
            return new(PostCommandStatus.Conflict, Error: "Only draft posts can be deleted.");
        }

        if (post.Version != version)
        {
            return new(
                PostCommandStatus.Conflict,
                Error: "The post has changed. Reload it before deleting."
            );
        }

        db.Posts.Remove(post);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);

            db.ChangeTracker.Clear();

            return new(
                PostCommandStatus.Conflict,
                Error: "The post has changed. Reload it before deleting."
            );
        }

        cancellationToken.ThrowIfCancellationRequested();

        await CommitAsync(transaction, context.WorkspaceId, postId, "deletion");

        return new(PostCommandStatus.Success, new DeletePostResponse(postId));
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

    private async Task<bool> MediaExistsAsync(
        Guid workspaceId,
        Guid? mediaAssetId,
        CancellationToken cancellationToken
    )
    {
        if (mediaAssetId is null)
        {
            return true;
        }

        return await db
            .MediaAssets.AsNoTracking()
            .AnyAsync(
                media => media.Id == mediaAssetId.Value && media.WorkspaceId == workspaceId,
                cancellationToken
            );
    }

    private static void ApplyPostFields(Post post, CreatePostRequest request, DateTime now)
    {
        post.Title = request.Title.Trim();

        post.Description = PostContentValidator.NormalizeOptionalText(request.Description);

        post.MediaAssetId = request.MediaAssetId;

        post.UpdatedAtUtc = now;
    }

    private void SynchronizePlatformContents(
        Post post,
        PostPlatformContentRequest[] requestedContents,
        DateTime now
    )
    {
        var requested = requestedContents.ToDictionary(content => ToPlatform(content.Platform));

        foreach (var existing in post.PlatformContents.ToList())
        {
            if (requested.TryGetValue(existing.Platform, out var content))
            {
                ApplyPlatformFields(existing, content, now);

                requested.Remove(existing.Platform);
            }
            else
            {
                post.PlatformContents.Remove(existing);

                db.PostPlatformContents.Remove(existing);
            }
        }

        foreach (var content in requested.Values)
        {
            var entity = CreatePlatformContent(post, content, now);

            post.PlatformContents.Add(entity);

            db.PostPlatformContents.Add(entity);
        }
    }

    private static PostPlatformContent CreatePlatformContent(
        Post post,
        PostPlatformContentRequest request,
        DateTime now
    )
    {
        var content = new PostPlatformContent
        {
            Id = Guid.NewGuid(),
            WorkspaceId = post.WorkspaceId,
            PostId = post.Id,
            Platform = ToPlatform(request.Platform),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        ApplyPlatformFields(content, request, now);

        return content;
    }

    private static void ApplyPlatformFields(
        PostPlatformContent content,
        PostPlatformContentRequest request,
        DateTime now
    )
    {
        content.Title = PostContentValidator.NormalizeOptionalText(request.Title);

        content.Body = request.Body.Trim();

        content.Tags = request.Tags.Select(PostContentValidator.NormalizeTag).ToArray();

        content.CallToAction = PostContentValidator.NormalizeOptionalText(request.CallToAction);

        content.UpdatedAtUtc = now;
    }

    private static bool IsMediaForeignKeyViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres
            && postgres.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && postgres.ConstraintName == "FK_Posts_MediaAssets_workspace_id_media_asset_id";
    }

    private async Task CommitAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        Guid workspaceId,
        Guid postId,
        string operation
    )
    {
        try
        {
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Post {Operation} commit outcome is uncertain. "
                    + "Workspace: {WorkspaceId}, Post: {PostId}.",
                operation,
                workspaceId,
                postId
            );

            throw;
        }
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
