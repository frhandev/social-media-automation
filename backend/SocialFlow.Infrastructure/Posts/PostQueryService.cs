using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Media;
using SocialFlow.Application.Posts;
using SocialFlow.Application.Posts.Contracts;
using SocialFlow.Domain.Posts;
using SocialFlow.Infrastructure.Media;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Posts;

public sealed class PostQueryService(ApplicationDbContext db, TimeProvider clock)
    : IPostQueryService
{
    public async Task<PostQueryResult<PagedResponse<PostListItemResponse>>> ListAsync(
        PostRequestContext context,
        PostListRequest request,
        CancellationToken cancellationToken = default
    )
    {
        if (
            !Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                new List<ValidationResult>(),
                validateAllProperties: true
            )
        )
        {
            return new(PostQueryStatus.InvalidInput);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, cancellationToken);

        if (access != PostQueryStatus.Success)
        {
            return new(access);
        }

        var query = db.Posts.AsNoTracking().Where(post => post.WorkspaceId == context.WorkspaceId);

        if (request.Status == "draft")
        {
            query = query.Where(post => post.WorkflowStatus == PostWorkflowStatus.Draft);
        }
        else if (request.Status == "ready")
        {
            query = query.Where(post => post.WorkflowStatus == PostWorkflowStatus.Ready);
        }

        if (request.Platform is not null)
        {
            var platform = request.Platform switch
            {
                "youtube" => PostPlatform.YouTube,

                "tiktok" => PostPlatform.TikTok,

                "instagram" => PostPlatform.Instagram,

                _ => throw new InvalidOperationException("Unexpected platform filter."),
            };

            query = query.Where(post =>
                post.PlatformContents.Any(content => content.Platform == platform)
            );
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request
                .Search.Trim()
                .Replace("!", "!!")
                .Replace("%", "!%")
                .Replace("_", "!_");

            var pattern = $"%{search}%";

            query = query.Where(post =>
                EF.Functions.ILike(post.Title, pattern, "!")
                || (post.Description != null && EF.Functions.ILike(post.Description, pattern, "!"))
            );
        }

        var totalItems = await query.CountAsync(cancellationToken);

        var offset = checked((request.Page - 1) * request.PageSize);

        var posts = await query
            .OrderByDescending(post => post.CreatedAtUtc)
            .ThenByDescending(post => post.Id)
            .Skip(offset)
            .Take(request.PageSize)
            .Select(post => new
            {
                post.Id,
                post.Title,
                post.WorkflowStatus,
                post.MediaAssetId,
                post.Version,
                post.CreatedAtUtc,
                post.UpdatedAtUtc,

                Platforms = post
                    .PlatformContents.OrderBy(content => content.Platform)
                    .Select(content => content.Platform)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var items = posts
            .Select(post => new PostListItemResponse(
                post.Id,
                post.Title,
                ToStatusValue(post.WorkflowStatus),
                post.MediaAssetId,
                post.Platforms.Select(ToPlatformValue).ToList(),
                post.Version,
                post.CreatedAtUtc,
                post.UpdatedAtUtc
            ))
            .ToList();

        var response = new PagedResponse<PostListItemResponse>(
            items,
            request.Page,
            request.PageSize,
            totalItems
        );

        await transaction.CommitAsync(cancellationToken);

        return new(PostQueryStatus.Success, response);
    }

    public async Task<PostQueryResult<PostDetailsResponse>> GetAsync(
        PostRequestContext context,
        Guid postId,
        CancellationToken cancellationToken = default
    )
    {
        if (postId == Guid.Empty)
        {
            return new(PostQueryStatus.InvalidInput);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, cancellationToken);

        if (access != PostQueryStatus.Success)
        {
            return new(access);
        }

        var post = await db
            .Posts.AsNoTracking()
            .Include(item => item.PlatformContents)
            .SingleOrDefaultAsync(
                item => item.Id == postId && item.WorkspaceId == context.WorkspaceId,
                cancellationToken
            );

        if (post is null)
        {
            return new(PostQueryStatus.NotFound);
        }

        var platformContents = post
            .PlatformContents.OrderBy(content => content.Platform)
            .Select(content => new PostPlatformContentResponse(
                ToPlatformValue(content.Platform),
                content.Title,
                content.Body,
                content.Tags,
                content.CallToAction
            ))
            .ToList();

        var response = new PostDetailsResponse(
            post.Id,
            post.WorkspaceId,
            post.CreatedByUserId,
            post.Title,
            post.Description,
            post.MediaAssetId,
            ToStatusValue(post.WorkflowStatus),
            platformContents,
            post.Version,
            post.CreatedAtUtc,
            post.UpdatedAtUtc
        );

        await transaction.CommitAsync(cancellationToken);

        return new(PostQueryStatus.Success, response);
    }

    private async Task<PostQueryStatus> ValidateAccessAsync(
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
            requireOwner: false,
            cancellationToken
        );

        return status switch
        {
            MediaUploadStatus.Success => PostQueryStatus.Success,

            MediaUploadStatus.InvalidInput => PostQueryStatus.InvalidInput,

            MediaUploadStatus.InvalidSession => PostQueryStatus.InvalidSession,

            MediaUploadStatus.WorkspaceUnavailable => PostQueryStatus.WorkspaceUnavailable,

            MediaUploadStatus.Forbidden => PostQueryStatus.Forbidden,

            _ => throw new InvalidOperationException("Unexpected post access result."),
        };
    }

    private static string ToStatusValue(PostWorkflowStatus status)
    {
        return status switch
        {
            PostWorkflowStatus.Draft => "draft",

            PostWorkflowStatus.Ready => "ready",

            _ => throw new InvalidOperationException("Unsupported post workflow status."),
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
}
