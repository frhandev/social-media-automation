using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SocialFlow.Application.Media;
using SocialFlow.Application.Media.DTOs;
using SocialFlow.Domain.Media;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Media;

public sealed class MediaUploadService(
    ApplicationDbContext db,
    IMediaStorage storage,
    TimeProvider clock,
    ILogger<MediaUploadService> logger
) : IMediaUploadService
{
    public async Task<MediaUploadResult> UploadAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        string fileName,
        string? contentType,
        Stream content,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(content);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var access = await MediaWorkspaceAccess.ValidateAsync(
            db,
            clock,
            userId,
            sessionId,
            workspaceId,
            requireOwner: true,
            cancellationToken: cancellationToken
        );

        if (access != MediaUploadStatus.Success)
        {
            return new MediaUploadResult(access);
        }

        var validation = await MediaUploadValidator.ValidateAsync(
            fileName,
            contentType,
            content,
            cancellationToken
        );

        if (validation.Status != MediaUploadStatus.Success)
        {
            return new MediaUploadResult(validation.Status);
        }

        var mediaId = Guid.NewGuid();

        var stored = false;
        var commitStarted = false;

        try
        {
            var size = await storage.SaveAsync(
                workspaceId,
                mediaId,
                content,
                validation.MaxBytes,
                cancellationToken
            );

            stored = true;

            var now = clock.GetUtcNow().UtcDateTime;

            var media = new MediaAsset
            {
                Id = mediaId,
                WorkspaceId = workspaceId,
                CreatedByUserId = userId,
                OriginalFileName = fileName,
                StorageKey = MediaAsset.CreateStorageKey(workspaceId, mediaId),
                MediaType = validation.MediaType,
                MimeType = validation.MimeType,
                SizeBytes = size,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };

            // Recheck session expiration after local file copying.
            access = await MediaWorkspaceAccess.ValidateAsync(
                db,
                clock,
                userId,
                sessionId,
                workspaceId,
                requireOwner: true,
                cancellationToken: cancellationToken
            );

            if (access != MediaUploadStatus.Success)
            {
                await CleanupAsync(workspaceId, mediaId);

                stored = false;

                return new MediaUploadResult(access);
            }

            db.MediaAssets.Add(media);

            await db.SaveChangesAsync(cancellationToken);

            var response = MediaResponse.FromAsset(media);

            cancellationToken.ThrowIfCancellationRequested();

            commitStarted = true;

            await transaction.CommitAsync(CancellationToken.None);

            return new MediaUploadResult(MediaUploadStatus.Success, response);
        }
        catch
        {
            if (stored && !commitStarted)
            {
                await CleanupAsync(workspaceId, mediaId);
            }
            else if (stored && commitStarted)
            {
                logger.LogError(
                    "Media commit outcome is uncertain. "
                        + "Reconcile workspace {WorkspaceId}, media {MediaId}.",
                    workspaceId,
                    mediaId
                );
            }

            throw;
        }
    }

    private async Task CleanupAsync(Guid workspaceId, Guid mediaId)
    {
        try
        {
            await storage.DeleteAsync(workspaceId, mediaId, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Media cleanup failed. Workspace: {WorkspaceId}, Media: {MediaId}.",
                workspaceId,
                mediaId
            );
        }
    }
}
