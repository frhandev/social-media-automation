using SocialFlow.Domain.Media;
using SocialFlow.Infrastructure.Media;

namespace SocialFlow.Tests.Unit;

public sealed class LocalMediaStorageTests : IDisposable
{
    private readonly string rootPath = Path.Combine(
        Path.GetTempPath(),
        $"socialflow-media-{Guid.NewGuid():N}"
    );

    private readonly Guid workspaceId = Guid.NewGuid();
    private readonly Guid mediaId = Guid.NewGuid();

    [Fact]
    public async Task SaveAndRead_ReturnsOriginalContent()
    {
        var storage = new LocalMediaStorage(rootPath);

        byte[] content = [1, 2, 3, 4, 5];

        using var input = new MemoryStream(content);

        var size = await storage.SaveAsync(workspaceId, mediaId, input, 1024);

        await using var output = await storage.OpenReadAsync(workspaceId, mediaId);

        using var result = new MemoryStream();

        await output.CopyToAsync(result);

        Assert.Equal(content.Length, size);
        Assert.Equal(content, result.ToArray());
    }

    [Fact]
    public async Task Delete_RemovesFile()
    {
        var storage = new LocalMediaStorage(rootPath);

        using var input = new MemoryStream(new byte[] { 1 });

        await storage.SaveAsync(workspaceId, mediaId, input, 1024);

        await storage.DeleteAsync(workspaceId, mediaId);

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            storage.OpenReadAsync(workspaceId, mediaId)
        );
    }

    [Fact]
    public async Task DuplicateWrite_DoesNotOverwriteFile()
    {
        var storage = new LocalMediaStorage(rootPath);

        using var first = new MemoryStream(new byte[] { 1 });
        using var second = new MemoryStream(new byte[] { 2 });

        await storage.SaveAsync(workspaceId, mediaId, first, 1024);

        await Assert.ThrowsAsync<IOException>(() =>
            storage.SaveAsync(workspaceId, mediaId, second, 1024)
        );

        await using var result = await storage.OpenReadAsync(workspaceId, mediaId);

        Assert.Equal(1, result.ReadByte());
    }

    [Fact]
    public async Task OversizedFile_IsRejectedAndCleanedUp()
    {
        var storage = new LocalMediaStorage(rootPath);

        using var input = new MemoryStream(new byte[] { 1, 2, 3, 4 });

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            storage.SaveAsync(workspaceId, mediaId, input, 3)
        );

        Assert.Empty(Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task EmptyFile_IsRejected()
    {
        var storage = new LocalMediaStorage(rootPath);

        using var input = new MemoryStream();

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            storage.SaveAsync(workspaceId, mediaId, input, 1024)
        );

        Assert.Empty(Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task SameMediaIdInDifferentWorkspaces_UsesSeparateFiles()
    {
        var storage = new LocalMediaStorage(rootPath);

        var otherWorkspaceId = Guid.NewGuid();

        using var first = new MemoryStream(new byte[] { 1 });
        using var second = new MemoryStream(new byte[] { 2 });

        await storage.SaveAsync(workspaceId, mediaId, first, 1024);

        await storage.SaveAsync(otherWorkspaceId, mediaId, second, 1024);

        await using var resultA = await storage.OpenReadAsync(workspaceId, mediaId);

        await using var resultB = await storage.OpenReadAsync(otherWorkspaceId, mediaId);

        Assert.Equal(1, resultA.ReadByte());
        Assert.Equal(2, resultB.ReadByte());
    }

    [Fact]
    public async Task EmptyIdentifiers_AreRejected()
    {
        var storage = new LocalMediaStorage(rootPath);

        using var input = new MemoryStream(new byte[] { 1 });

        await Assert.ThrowsAsync<ArgumentException>(() =>
            storage.SaveAsync(Guid.Empty, mediaId, input, 1024)
        );

        Assert.Throws<ArgumentException>(() =>
            MediaAsset.CreateStorageKey(workspaceId, Guid.Empty)
        );
    }

    [Fact]
    public async Task CancelledOperation_DoesNotCreateFile()
    {
        var storage = new LocalMediaStorage(rootPath);

        using var input = new MemoryStream(new byte[] { 1 });

        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            storage.SaveAsync(workspaceId, mediaId, input, 1024, cancellation.Token)
        );

        Assert.False(Directory.Exists(rootPath));
    }

    [Fact]
    public void RelativeRootPath_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new LocalMediaStorage("relative/media"));
    }

    public void Dispose()
    {
        if (Directory.Exists(rootPath))
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }
}
