using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies that deferred waveform identities describe retained decoding inputs and generation options.</summary>
public sealed class AudioWaveformCacheRequestTests
{
    /// <summary>Preparing a request neither hashes its input nor creates cache storage on the playback admission path.</summary>
    [Fact]
    public async Task IdentityAndStorageRemainDeferredUntilOpen()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var directory = Path.Combine(folder.Root, "waveforms");
        var resolutions = 0;
        var request = new AudioWaveformCacheRequest(directory, "test-pcm-v1", _ =>
        {
            resolutions++;
            return ValueTask.FromResult(new AudioWaveformCacheKey([1, 2, 3]));
        });

        Assert.Equal(0, resolutions);
        Assert.False(Directory.Exists(directory));
        Assert.NotNull(await request.OpenAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, resolutions);
    }

    /// <summary>Bytes, decoder interpretation and each envelope option independently prevent a stale cache hit.</summary>
    /// <param name="changedInput">The single identity field changed after storing the original envelope.</param>
    [Theory]
    [InlineData("bytes")]
    [InlineData("decoder")]
    [InlineData("maximumBins")]
    [InlineData("readBufferFrames")]
    public async Task ChangedPreparedInputOrRecipeMissesCache(string changedInput)
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var path = Path.Combine(folder.Root, "prepared.wav");
        var directory = Path.Combine(folder.Root, "waveforms");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4], TestContext.Current.CancellationToken);
        var originalRequest = AudioWaveformCacheRequest.FromPreparedFile(directory, path, "test-pcm-v1",
            new AudioWaveformOptions(32, 64));
        var original =
            Assert.IsType<AudioWaveformCacheEntry>(
                await originalRequest.OpenAsync(TestContext.Current.CancellationToken));
        Assert.True(original.TryStore(CreateEnvelope(), TestContext.Current.CancellationToken));

        if (changedInput == "bytes")
        {
            await File.WriteAllBytesAsync(path, [1, 2, 3, 5], TestContext.Current.CancellationToken);
        }

        var changedRequest = AudioWaveformCacheRequest.FromPreparedFile(directory, path,
            changedInput == "decoder" ? "test-pcm-v2" : "test-pcm-v1",
            new AudioWaveformOptions(changedInput == "maximumBins" ? 64 : 32,
                changedInput == "readBufferFrames" ? 32 : 64));
        var changed =
            Assert.IsType<AudioWaveformCacheEntry>(
                await changedRequest.OpenAsync(TestContext.Current.CancellationToken));

        Assert.Null(changed.TryRead(TestContext.Current.CancellationToken));
        Assert.NotNull(original.TryRead(TestContext.Current.CancellationToken));
    }

    /// <summary>A canceled content fingerprint cannot return a cache handle, even if its resolver ignores cancellation.</summary>
    [Fact]
    public async Task CancellationAfterIdentityResolutionRejectsTheEntry()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var request = new AudioWaveformCacheRequest(Path.Combine(folder.Root, "waveforms"), "test-pcm-v1", _ =>
        {
            lifetime.Cancel();
            return ValueTask.FromResult(new AudioWaveformCacheKey([1, 2, 3]));
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request.OpenAsync(lifetime.Token).AsTask());
        Assert.Null(request.LastError);
    }

    /// <summary>An unavailable prepared input reports an optional failure without manufacturing a persistent identity.</summary>
    [Fact]
    public async Task MissingPreparedInputReturnsNoEntry()
    {
        using var folder = new ThumbnailCacheTestDirectory();
        var request = AudioWaveformCacheRequest.FromPreparedFile(Path.Combine(folder.Root, "waveforms"),
            Path.Combine(folder.Root, "missing.wav"), "test-pcm-v1");

        Assert.Null(await request.OpenAsync(TestContext.Current.CancellationToken));
        Assert.False(string.IsNullOrWhiteSpace(request.LastError));
    }

    /// <summary>Creates a complete bounded envelope so these checks isolate identity rather than decoder behavior.</summary>
    private static AudioWaveformEnvelope CreateEnvelope()
    {
        return new AudioWaveformEnvelope(1000, 1, 1, 1, 1, true, 0, 0, [new AudioWaveformPeak(-.25f, .5f)]);
    }
}
