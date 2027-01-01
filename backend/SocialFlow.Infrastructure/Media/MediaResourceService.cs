using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Media;
using SocialFlow.Application.Media.DTOs;
using SocialFlow.Domain.Media;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Media;

public sealed class MediaResourceService(
    ApplicationDbContext db,
    IMediaStorage storage,
    TimeProvider clock,
    ILogger<MediaResourceService> logger
) : IMediaResourceService
{
    public async Task<MediaResourceResult<PagedResponse<MediaResponse>>> ListAsync(
        MediaRequestContext context,
        MediaListRequest request,
        CancellationToken cancellationToken = default
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, requireOwner: false, cancellationToken);

        if (access != MediaResourceStatus.Success)
        {
            return new(access);
        }

        var query = db
            .MediaAssets.AsNoTracking()
            .Where(media => media.WorkspaceId == context.WorkspaceId);

        if (request.Type == "image")
        {
            query = query.Where(media => media.MediaType == MediaType.Image);
        }
        else if (request.Type == "video")
        {
            query = query.Where(media => media.MediaType == MediaType.Video);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request
                .Search.Trim()
                .Replace("!", "!!")
                .Replace("%", "!%")
                .Replace("_", "!_");

            var pattern = $"%{search}%";

            query = query.Where(media => EF.Functions.ILike(media.OriginalFileName, pattern, "!"));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        var offset = checked((request.Page - 1) * request.PageSize);

        var assets = await query
            .OrderByDescending(media => media.CreatedAtUtc)
            .ThenByDescending(media => media.Id)
            .Skip(offset)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var items = assets.Select(MediaResponse.FromAsset).ToList();

        var response = new PagedResponse<MediaResponse>(
            items,
            request.Page,
            request.PageSize,
            totalItems
        );

        await transaction.CommitAsync(cancellationToken);

        return new(MediaResourceStatus.Success, response);
    }

    public async Task<MediaResourceResult<MediaResponse>> GetAsync(
        MediaRequestContext context,
        Guid mediaId,
        CancellationToken cancellationToken = default
    )
    {
        if (mediaId == Guid.Empty)
        {
            return new(MediaResourceStatus.InvalidInput);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, requireOwner: false, cancellationToken);

        if (access != MediaResourceStatus.Success)
        {
            return new(access);
        }

        var asset = await db
            .MediaAssets.AsNoTracking()
            .SingleOrDefaultAsync(
                media => media.Id == mediaId && media.WorkspaceId == context.WorkspaceId,
                cancellationToken
            );

        if (asset is null)
        {
            return new(MediaResourceStatus.NotFound);
        }

        var response = MediaResponse.FromAsset(asset);

        await transaction.CommitAsync(cancellationToken);

        return new(MediaResourceStatus.Success, response);
    }

    public async Task<MediaResourceResult<MediaContent>> OpenContentAsync(
        MediaRequestContext context,
        Guid mediaId,
        CancellationToken cancellationToken = default
    )
    {
        if (mediaId == Guid.Empty)
        {
            return new(MediaResourceStatus.InvalidInput);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, requireOwner: false, cancellationToken);

        if (access != MediaResourceStatus.Success)
        {
            return new(access);
        }

        var asset = await db
            .MediaAssets.AsNoTracking()
            .SingleOrDefaultAsync(
                media => media.Id == mediaId && media.WorkspaceId == context.WorkspaceId,
                cancellationToken
            );

        if (asset is null)
        {
            return new(MediaResourceStatus.NotFound);
        }

        var allowedMimeType = asset.MediaType switch
        {
            MediaType.Image => asset.MimeType is "image/jpeg" or "image/png" or "image/webp",

            MediaType.Video => asset.MimeType == "video/mp4",

            _ => false,
        };

        if (!allowedMimeType)
        {
            throw new InvalidOperationException("Stored media has an unsupported MIME type.");
        }

        Stream content;

        try
        {
            content = await storage.OpenReadAsync(context.WorkspaceId, mediaId, cancellationToken);
        }
        catch (Exception exception)
            when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            logger.LogWarning(
                "Media content missing. Workspace: {WorkspaceId}, Media: {MediaId}.",
                context.WorkspaceId,
                mediaId
            );

            return new(MediaResourceStatus.NotFound);
        }

        try
        {
            if (!content.CanRead || !content.CanSeek || content.Length != asset.SizeBytes)
            {
                throw new InvalidDataException("Stored media content is inconsistent.");
            }

            await transaction.CommitAsync(cancellationToken);

            return new(MediaResourceStatus.Success, new MediaContent(content, asset.MimeType));
        }
        catch
        {
            await content.DisposeAsync();

            throw;
        }
    }

    public async Task<MediaResourceStatus> DeleteAsync(
        MediaRequestContext context,
        Guid mediaId,
        CancellationToken cancellationToken = default
    )
    {
        if (mediaId == Guid.Empty)
        {
            return MediaResourceStatus.InvalidInput;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await ValidateAccessAsync(context, requireOwner: true, cancellationToken);

        if (access != MediaResourceStatus.Success)
        {
            return access;
        }

        var asset = await db.MediaAssets.SingleOrDefaultAsync(
            media => media.Id == mediaId && media.WorkspaceId == context.WorkspaceId,
            cancellationToken
        );

        if (asset is null)
        {
            return MediaResourceStatus.NotFound;
        }

        var isLinkedToPost = await db
            .Posts.AsNoTracking()
            .AnyAsync(
                post => post.WorkspaceId == context.WorkspaceId && post.MediaAssetId == mediaId,
                cancellationToken
            );

        if (isLinkedToPost)
        {
            return MediaResourceStatus.InUse;
        }

        db.MediaAssets.Remove(asset);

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

            db.Entry(asset).State = EntityState.Unchanged;

            return MediaResourceStatus.InUse;
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Media deletion commit outcome is uncertain. "
                    + "Workspace: {WorkspaceId}, Media: {MediaId}.",
                context.WorkspaceId,
                mediaId
            );

            throw;
        }

        try
        {
            await storage.DeleteAsync(context.WorkspaceId, mediaId, CancellationToken.None);
        }
        catch (Exception exception)
            when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            // The physical file is already missing.
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Media record deleted, but physical cleanup failed. "
                    + "Workspace: {WorkspaceId}, Media: {MediaId}.",
                context.WorkspaceId,
                mediaId
            );
        }

        return MediaResourceStatus.Success;
    }

    private async Task<MediaResourceStatus> ValidateAccessAsync(
        MediaRequestContext context,
        bool requireOwner,
        CancellationToken cancellationToken
    )
    {
        var status = await MediaWorkspaceAccess.ValidateAsync(
            db,
            clock,
            context.UserId,
            context.SessionId,
            context.WorkspaceId,
            requireOwner,
            cancellationToken
        );

        return status switch
        {
            MediaUploadStatus.Success => MediaResourceStatus.Success,

            MediaUploadStatus.InvalidInput => MediaResourceStatus.InvalidInput,

            MediaUploadStatus.InvalidSession => MediaResourceStatus.InvalidSession,

            MediaUploadStatus.WorkspaceUnavailable => MediaResourceStatus.WorkspaceUnavailable,

            MediaUploadStatus.Forbidden => MediaResourceStatus.Forbidden,

            _ => throw new InvalidOperationException("Unexpected media access result."),
        };
    }
}
