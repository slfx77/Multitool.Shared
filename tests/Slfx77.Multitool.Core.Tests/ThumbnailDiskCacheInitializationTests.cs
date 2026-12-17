using Slfx77.Multitool.Core.Caching;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks direct disk-cache construction observes cancellation without changing existing configuration or
///     artwork.
/// </summary>
public sealed class ThumbnailDiskCacheInitializationTests
{
    /// <summary>Checks a pre-canceled constructor performs no cache-directory creation.</summary>
    [Fact]
    public void PreCanceledConstructionDoesNotCreateStorage()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "not-created");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            new ThumbnailDiskCache(path, cancellationToken: canceled.Token));

        Assert.False(Directory.Exists(path));
    }

    /// <summary>Checks canceled root-lease admission preserves the complete prior configuration and cached pixels.</summary>
    [Fact]
    public async Task CanceledConstructionPreservesExistingCache()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var original = new ThumbnailDiskCache(folder.Root);
        var key = ThumbnailCacheTestDirectory.Key("existing-before-canceled-open");
        Assert.True(
            original.TryStore(key, ThumbnailCacheTestDirectory.Image(37), TestContext.Current.CancellationToken));
        var configuration = File.ReadAllBytes(Path.Combine(folder.Root, ".configuration"));
        var artwork = File.ReadAllBytes(folder.Entry(key));
        using var held = new FileStream(Path.Combine(folder.Root, ".lease"), FileMode.Open, FileAccess.ReadWrite,
            FileShare.None);
        await using var attempt = new ThumbnailCacheInitializationAttempt<ThumbnailDiskCache>(
            token => new ThumbnailDiskCache(folder.Root, cancellationToken: token),
            TestContext.Current.CancellationToken);
        Assert.True(attempt.WaitUntilBlocked());

        attempt.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => attempt.Completion);

        Assert.Equal(attempt.Token, error.CancellationToken);
        Assert.Equal(configuration, File.ReadAllBytes(Path.Combine(folder.Root, ".configuration")));
        Assert.Equal(artwork, File.ReadAllBytes(folder.Entry(key)));
        held.Dispose();
        var reopened = new ThumbnailDiskCache(folder.Root, cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(reopened.TryRead(key, TestContext.Current.CancellationToken)!.Pixels.ToArray(),
            pixel => Assert.Equal((byte)37, pixel));
    }
}
