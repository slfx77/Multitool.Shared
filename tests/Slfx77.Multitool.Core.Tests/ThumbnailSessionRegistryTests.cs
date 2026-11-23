using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks combined retained-source accounting at the production registry boundary.</summary>
public sealed class ThumbnailSessionRegistryTests
{
    /// <summary>A current source and an older source awaiting drain share one pressure budget, preserving newer artwork first.</summary>
    [Fact]
    public async Task CurrentAndDetachedSourcesShareOneTrimTarget()
    {
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var older = CreateSession((_, _) =>
        {
            entered.TrySetResult();
            // Keep the detached source blocked despite its retirement token until cleanup releases it.
            if (!release.Wait(TimeSpan.FromSeconds(10), CancellationToken.None))
            {
                throw new TimeoutException("The retained source worker was not released.");
            }
        });
        await using var current = CreateSession();
        var registry = new ThumbnailSessionRegistry<int>();
        registry.Add(older);
        registry.Add(current);
        Assert.True(older.Cache.Set(1, Image(2)));
        Assert.True(current.Cache.Set(2, Image(1)));
        Assert.True(older.Worker.Enqueue(new ThumbnailCacheTestItem { Reference = 3, DisplayName = "blocked" }));
        Task? retirement = null;
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            retirement = older.DisposeAsync().AsTask();
            Assert.False(retirement.IsCompleted);
            Assert.Equal(new CacheStatistics(2, 12, 0, 0, 0), registry.Statistics);

            Assert.Equal(8, await Task.Run(() => registry.TrimToBytes(5), TestContext.Current.CancellationToken));
            Assert.Equal(new CacheStatistics(1, 4, 0, 0, 1), registry.Statistics);
            Assert.False(older.Cache.Contains(1));
            Assert.True(current.Cache.Contains(2));
            Assert.False(retirement.IsCompleted);
            Assert.Equal(0, registry.TrimToBytes(5));
        }
        finally
        {
            release.Set();
            // Cancellation of the test does not release its ownership of the source drain.
            if (retirement is not null)
            {
                await retirement.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
            }
        }

        registry.CompleteRetirement(older);
        Assert.Equal(new CacheStatistics(1, 4, 0, 0, 1), registry.Statistics);
        await current.DisposeAsync();
        registry.CompleteRetirement(current);
        Assert.Equal(new CacheStatistics(0, 0, 0, 0, 2), registry.Statistics);
        Assert.Equal(0, registry.TrimToBytes(0));
    }

    /// <summary>Concurrent observations see each stable final cache exactly once while membership transfers to scalar history.</summary>
    [Fact]
    public async Task ConcurrentRetirementObservationsDoNotDuplicateLifetimeCounters()
    {
        const int sourceCount = 8;
        var registry = new ThumbnailSessionRegistry<int>();
        var sources = new List<ThumbnailSession<int>>();
        try
        {
            for (var index = 0; index < sourceCount; index++)
            {
                var source = CreateSession();
                sources.Add(source);
                registry.Add(source);
                Assert.False(source.Cache.TryGet(index, out _));
                Assert.True(source.Cache.Set(index, Image(1)));
                Assert.True(source.Cache.TryGet(index, out _));
                await source.DisposeAsync();
            }

            var expected = new CacheStatistics(0, 0, sourceCount, sourceCount, sourceCount);
            Assert.Equal(expected, registry.Statistics);
            foreach (var source in sources)
            {
                using var start = new Barrier(2);
                var observe = Task.Run(() =>
                {
                    Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
                    for (var sample = 0; sample < 256; sample++)
                    {
                        Assert.Equal(expected, registry.Statistics);
                    }
                }, TestContext.Current.CancellationToken);
                var retire = Task.Run(() =>
                {
                    Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
                    registry.CompleteRetirement(source);
                    // An already completed membership transfer cannot add the same scalar counters twice.
                    registry.CompleteRetirement(source);
                }, TestContext.Current.CancellationToken);
                // Both cancellable tasks must settle before the shared barrier is disposed.
                await Task.WhenAll(observe, retire).WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
                Assert.Equal(expected, registry.Statistics);
            }

            Assert.Equal(0, registry.TrimToBytes(0));
        }
        finally
        {
            foreach (var source in sources)
            {
                await source.DisposeAsync();
            }
        }
    }

    /// <summary>Creates a real source worker with an optional blocking work callback for retirement tests.</summary>
    /// <param name="work">The callback needed by the test, or an idle callback when no work is queued.</param>
    /// <returns>A production session owned and drained by the calling test.</returns>
    private static ThumbnailSession<int> CreateSession(Action<ThumbnailSession<int>, ThumbnailItem<int>>? work = null)
    {
        return new ThumbnailSession<int>(static (_, _, _) => null, work ?? (static (_, _) => { }),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a one-row image with a precise four-byte-per-pixel cache charge.</summary>
    /// <param name="width">The pixel count in the image row.</param>
    /// <returns>An image-only thumbnail without additional diagnostics.</returns>
    private static ThumbnailContent Image(int width)
    {
        return new ThumbnailContent(new DecodedImage(width, 1, new byte[4 * width]));
    }
}
