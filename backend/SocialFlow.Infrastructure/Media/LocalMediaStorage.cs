using SocialFlow.Application.Media;
using SocialFlow.Domain.Media;

namespace SocialFlow.Infrastructure.Media;

public sealed class LocalMediaStorage : IMediaStorage
{
    private readonly string rootPath;

    public LocalMediaStorage(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);

        if (!Path.IsPathFullyQualified(rootPath))
        {
            throw new ArgumentException(
                "Media storage root must be an absolute path.",
                nameof(rootPath)
            );
        }

        this.rootPath = Path.GetFullPath(rootPath);
    }

    public async Task<long> SaveAsync(
        Guid workspaceId,
        Guid mediaId,
        Stream content,
        long maxBytes,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!content.CanRead)
        {
            throw new ArgumentException("Content stream must be readable.", nameof(content));
        }

        if (maxBytes <= 0 || maxBytes > MediaAsset.MaxSizeBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var destination = GetPath(workspaceId, mediaId);

        var directory = Path.GetDirectoryName(destination)!;

        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");

        var ownsTemporaryFile = false;
        long totalBytes = 0;

        try
        {
            await using (
                var output = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true
                )
            )
            {
                ownsTemporaryFile = true;

                var buffer = new byte[81920];

                while (true)
                {
                    var read = await content.ReadAsync(buffer.AsMemory(), cancellationToken);

                    if (read == 0)
                    {
                        break;
                    }

                    if (read > maxBytes - totalBytes)
                    {
                        throw new InvalidDataException("Media file exceeds the allowed size.");
                    }

                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);

                    totalBytes += read;
                }

                if (totalBytes == 0)
                {
                    throw new InvalidDataException("Media file is empty.");
                }

                await output.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            File.Move(temporaryPath, destination, overwrite: false);

            ownsTemporaryFile = false;

            return totalBytes;
        }
        finally
        {
            if (ownsTemporaryFile)
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public Task<Stream> OpenReadAsync(
        Guid workspaceId,
        Guid mediaId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = GetPath(workspaceId, mediaId);

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 81920,
            useAsync: true
        );

        return Task.FromResult(stream);
    }

    public Task DeleteAsync(
        Guid workspaceId,
        Guid mediaId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = GetPath(workspaceId, mediaId);

        File.Delete(path);

        return Task.CompletedTask;
    }

    private string GetPath(Guid workspaceId, Guid mediaId)
    {
        var key = MediaAsset.CreateStorageKey(workspaceId, mediaId);

        return Path.Combine(rootPath, key.Replace('/', Path.DirectorySeparatorChar));
    }
}
