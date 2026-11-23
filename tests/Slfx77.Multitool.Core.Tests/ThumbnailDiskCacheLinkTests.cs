using Slfx77.Multitool.Core.Caching;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies metadata recovery cannot write through existing links to unrelated files.</summary>
public sealed class ThumbnailDiskCacheLinkTests
{
    /// <summary>Atomic state publication replaces linked metadata and unlinks stale temps without touching their targets.</summary>
    [Theory]
    [InlineData(".state")]
    [InlineData(".state.new")]
    public void StateLinksDoNotModifyExternalFile(string metadataName)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(Path.Combine(folder.Root, "cache"));
        var key = ThumbnailCacheTestDirectory.Key("metadata-link");
        Assert.True(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(5), TestContext.Current.CancellationToken));
        var external = Path.Combine(folder.Root, "external.txt");
        File.WriteAllText(external, "Unrelated file remains unchanged.");
        var metadata = Path.Combine(Path.GetDirectoryName(folder.Entry(key))!, metadataName);
        File.Delete(metadata);
        CreateLink(metadata, external);
        Assert.NotNull(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.Equal("Unrelated file remains unchanged.", File.ReadAllText(external));
        Assert.Null(new FileInfo(Path.Combine(Path.GetDirectoryName(metadata)!, ".state")).LinkTarget);
    }

    /// <summary>Initial configuration creation unlinks a stale linked temporary instead of truncating its target.</summary>
    [Fact]
    public void ConfigurationTemporaryLinkDoesNotModifyExternalFile()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var directory = Path.Combine(folder.Root, "cache");
        Directory.CreateDirectory(directory);
        var external = Path.Combine(folder.Root, "external.txt");
        File.WriteAllText(external, "Unrelated configuration.");
        CreateLink(Path.Combine(directory, ".configuration.new"), external);
        Assert.NotNull(new ThumbnailDiskCache(directory));
        Assert.Equal("Unrelated configuration.", File.ReadAllText(external));
    }

    /// <summary>A dangling lease link is rejected before it can create an external target.</summary>
    [Fact]
    public void DanglingLeaseLinkDoesNotCreateExternalFile()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var directory = Path.Combine(folder.Root, "cache");
        Directory.CreateDirectory(directory);
        var external = Path.Combine(folder.Root, "must-not-exist.txt");
        CreateLink(Path.Combine(directory, ".lease"), external);
        Assert.Throws<IOException>(() => new ThumbnailDiskCache(directory));
        Assert.False(File.Exists(external));
    }

    /// <summary>Invalid nonempty leases are rejected without truncation, preserving possible hard-link targets.</summary>
    [Fact]
    public void NonemptyLeaseIsRejectedWithoutMutation()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, ".lease");
        File.WriteAllText(path, "Not a cache-owned empty lease.");
        Assert.Throws<InvalidDataException>(() => new ThumbnailDiskCache(folder.Root));
        Assert.Equal("Not a cache-owned empty lease.", File.ReadAllText(path));
        Assert.False(File.Exists(Path.Combine(folder.Root, ".configuration")));
    }

    /// <summary>Corrupt shard lease metadata disables cache access while leaving ordinary source decoding available.</summary>
    [Fact]
    public void NonemptyShardLeaseReturnsMissWithoutMutation()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var cache = new ThumbnailDiskCache(folder.Root);
        var key = ThumbnailCacheTestDirectory.Key("invalid-shard-lease");
        Assert.True(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(23), TestContext.Current.CancellationToken));
        var entry = folder.Entry(key);
        var original = File.ReadAllBytes(entry);
        var lease = Path.Combine(Path.GetDirectoryName(entry)!, ".lease");
        File.WriteAllText(lease, "Invalid owned metadata.");
        Assert.Null(cache.TryRead(key, TestContext.Current.CancellationToken));
        Assert.False(cache.TryStore(key, ThumbnailCacheTestDirectory.Image(24), TestContext.Current.CancellationToken));
        Assert.NotNull(cache.LastError);
        Assert.Equal("Invalid owned metadata.", File.ReadAllText(lease));
        Assert.Equal(original, File.ReadAllBytes(entry));
    }

    /// <summary>Clear and Off refuse linked shard directories without deleting files or writing metadata in their targets.</summary>
    /// <param name="disable">Whether to apply Off instead of clearing the open cache.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClearingOrDisablingRefusesLinkedShardWithoutChangingTarget(bool disable)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var directory = Path.Combine(folder.Root, "cache");
        var cache = new ThumbnailDiskCache(directory);
        var external = Path.Combine(folder.Root, "external");
        Directory.CreateDirectory(external);
        var entry = Path.Combine(external, new string('0', 64) + ".thumb");
        var pending = Path.Combine(external, ".pending-" + new string('1', 32) + ".tmp");
        var bytes = Enumerable.Repeat((byte)23, 84).ToArray();
        File.WriteAllBytes(entry, bytes);
        File.WriteAllText(pending, "Unrelated pending contents.");
        var before = Directory.GetFiles(external).Order().ToArray();
        var shard = Path.Combine(directory, "00");
        CreateLink(shard, external, true);
        try
        {
            if (disable)
            {
                Assert.Throws<IOException>(() => ThumbnailDiskCache.ApplyLimit(directory, ThumbnailCacheLimit.Off,
                    null, TestContext.Current.CancellationToken));
            }
            else
            {
                Assert.Throws<IOException>(() => cache.Clear(TestContext.Current.CancellationToken));
            }

            Assert.Equal(before, Directory.GetFiles(external).Order().ToArray());
            Assert.Equal(bytes, File.ReadAllBytes(entry));
            Assert.Equal("Unrelated pending contents.", File.ReadAllText(pending));
        }
        finally
        {
            Directory.Delete(shard);
        }
    }

    /// <summary>Creates an actual filesystem link or records the host's missing link privilege as a validation gap.</summary>
    /// <param name="path">The test-owned link path.</param>
    /// <param name="target">The target to preserve.</param>
    /// <param name="directory">Whether the target is a directory.</param>
    private static void CreateLink(string path, string target, bool directory = false)
    {
        try
        {
            if (directory)
            {
                Directory.CreateSymbolicLink(path, target);
            }
            else
            {
                File.CreateSymbolicLink(path, target);
            }
        }
        catch (UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links is not permitted on this host.");
        }
        catch (IOException error) when (OperatingSystem.IsWindows() && (error.HResult & 0xffff) == 1314)
        {
            Assert.Skip("Windows has not granted this process the symbolic-link privilege.");
        }
    }
}
