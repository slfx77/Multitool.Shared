// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Tests.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The view's window cache: hits served from RAM without a read, misses read as whole 64 KiB windows, least recently
///     used eviction at 16 windows, never more than 1 MiB resident, windows just behind the viewport kept on a
///     forward-replay source, and only the latest request answered. Source byte i is i mod 251 throughout.
/// </summary>
public sealed class ByteWindowCacheTests
{
    private const int Window = 65_536;

    /// <summary>The first request reads its whole window; a second inside it reads nothing; one in the next window reads that.</summary>
    [Fact]
    public async Task AHitIsServedWithoutReadingAgain()
    {
        await using var probe = new ByteSourceProbe(1_000_000);
        var cache = new ByteWindowCache(probe);

        var first = await cache.ReadLatestAsync(100, 32, TestContext.Current.CancellationToken);
        Assert.Equal(Expected(100, 32), first);
        Assert.Equal((0L, Window), Assert.Single(probe.Reads));

        var second = await cache.ReadLatestAsync(200, 16, TestContext.Current.CancellationToken);
        Assert.Equal(Expected(200, 16), second);
        Assert.Single(probe.Reads);

        var third = await cache.ReadLatestAsync(70_000, 16, TestContext.Current.CancellationToken);
        Assert.Equal(Expected(70_000, 16), third);
        Assert.Equal(2, probe.Reads.Count);
        Assert.Equal(((long)Window, Window), probe.Reads[1]);
        Assert.Same(probe, cache.Source);
    }

    /// <summary>A request across a window edge reads both windows once and copies the bytes on both sides of the edge.</summary>
    [Fact]
    public async Task ARequestAcrossAWindowEdgeReadsBothWindows()
    {
        await using var probe = new ByteSourceProbe(200_000);
        var cache = new ByteWindowCache(probe);

        var bytes = await cache.ReadLatestAsync(65_530, 12, TestContext.Current.CancellationToken);
        var again = await cache.ReadLatestAsync(65_530, 12, TestContext.Current.CancellationToken);

        Assert.Equal(Expected(65_530, 12), bytes);
        Assert.Equal(Expected(65_530, 12), again);
        Assert.Equal(new[] { (0L, Window), ((long)Window, Window) }, probe.Reads);
    }

    /// <summary>
    ///     With 16 windows resident, a seventeenth evicts the least recently used one: window 1, because window 0 was
    ///     used again just before. Reading window 1 again needs a new read; window 0 does not.
    /// </summary>
    [Fact]
    public async Task TheLeastRecentlyUsedWindowIsEvictedAtSixteen()
    {
        await using var probe = new ByteSourceProbe(20L * Window);
        var cache = new ByteWindowCache(probe);
        for (var window = 0; window < 16; window++)
        {
            await cache.ReadLatestAsync((long)window * Window, 1, TestContext.Current.CancellationToken);
        }

        Assert.Equal(16, cache.ResidentWindows);
        await cache.ReadLatestAsync(0, 1, TestContext.Current.CancellationToken);
        Assert.Equal(16, probe.Reads.Count);

        await cache.ReadLatestAsync(16L * Window, 1, TestContext.Current.CancellationToken);

        Assert.Equal(16, cache.ResidentWindows);
        Assert.True(cache.IsResident(0));
        Assert.False(cache.IsResident(Window));
        Assert.True(cache.IsResident(2L * Window));
        await cache.ReadLatestAsync(5, 1, TestContext.Current.CancellationToken);
        Assert.Equal(17, probe.Reads.Count);
        await cache.ReadLatestAsync(Window, 1, TestContext.Current.CancellationToken);
        Assert.Equal(18, probe.Reads.Count);
        Assert.Equal(((long)Window, Window), probe.Reads[^1]);
    }

    /// <summary>
    ///     Reading 41 windows never keeps more than 1 MiB; at the end windows 25 to 40 are resident, the last of them
    ///     only 100 bytes long because the source ends there.
    /// </summary>
    [Fact]
    public async Task ResidencyNeverPassesOneMebibyte()
    {
        await using var probe = new ByteSourceProbe((40L * Window) + 100);
        var cache = new ByteWindowCache(probe);

        for (var window = 0; window <= 40; window++)
        {
            await cache.ReadLatestAsync((long)window * Window, 64, TestContext.Current.CancellationToken);
            Assert.InRange(cache.ResidentBytes, 0, 1_048_576);
        }

        Assert.Equal(1_048_576L, ByteWindowCache.MaximumBytes);
        Assert.Equal(16, cache.ResidentWindows);
        Assert.Equal((15L * Window) + 100, cache.ResidentBytes);
        Assert.Equal((40L * Window, 100), probe.Reads[^1]);
    }

    /// <summary>
    ///     Windows 0 to 3, then 100 to 111, fill the cache; a request in window 4 must evict one. A random-access source
    ///     evicts window 0, the least recently used. A forward-replay source keeps windows 0 to 3, just behind the
    ///     viewport, and evicts window 100 instead, so scrolling back to window 2 reads nothing.
    /// </summary>
    [Fact]
    public async Task AForwardReplaySourceKeepsTheWindowsJustBehindTheViewport()
    {
        await using var randomAccess = new ByteSourceProbe(200L * Window);
        await using var forwardReplay = new ByteSourceProbe(200L * Window, ByteSourceAccess.ForwardReplay);
        var plain = await FillThenReadWindowFourAsync(randomAccess);
        var replaying = await FillThenReadWindowFourAsync(forwardReplay);

        Assert.False(plain.IsResident(0));
        Assert.True(plain.IsResident(100L * Window));
        for (var window = 0; window <= 4; window++)
        {
            Assert.True(replaying.IsResident((long)window * Window));
        }

        Assert.False(replaying.IsResident(100L * Window));
        Assert.True(replaying.IsResident(101L * Window));
        var reads = forwardReplay.Reads.Count;
        Assert.Equal(Expected((2L * Window) + 7, 9),
            await replaying.ReadLatestAsync((2L * Window) + 7, 9, TestContext.Current.CancellationToken));
        Assert.Equal(reads, forwardReplay.Reads.Count);
    }

    /// <summary>
    ///     While the first request's read is held, two more arrive. When the read finishes, its window is kept but the
    ///     first request returns null; the second never reads and returns null; only the third, the latest, gets bytes.
    /// </summary>
    [Fact]
    public async Task OnlyTheLatestRequestIsAnswered()
    {
        var held = new HeldByteSource(30L * Window);
        var cache = new ByteWindowCache(held);
        var first = cache.ReadLatestAsync(0, 16, TestContext.Current.CancellationToken).AsTask();
        await held.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var second = cache.ReadLatestAsync(10L * Window, 16, TestContext.Current.CancellationToken).AsTask();
        var third = cache.ReadLatestAsync(20L * Window, 16, TestContext.Current.CancellationToken).AsTask();
        Assert.False(first.IsCompleted);
        Assert.False(second.IsCompleted);

        held.Release();

        Assert.Null(await first);
        Assert.Null(await second);
        Assert.Equal(Expected(20L * Window, 16), await third);
        Assert.Equal(new[] { 0L, 20L * Window }, held.Reads);
        Assert.True(cache.IsResident(0));
        Assert.False(cache.IsResident(10L * Window));
        Assert.Equal(1, held.MaximumConcurrentReads);
    }

    /// <summary>
    ///     A request canceled while it waits behind a held read ends at once, yet a later request still waits for the
    ///     held read: reads never overlap.
    /// </summary>
    [Fact]
    public async Task ACanceledWaitDoesNotLetReadsOverlap()
    {
        var held = new HeldByteSource(30L * Window);
        var cache = new ByteWindowCache(held);
        var first = cache.ReadLatestAsync(0, 16, TestContext.Current.CancellationToken).AsTask();
        await held.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        using var call = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var canceled = cache.ReadLatestAsync(5L * Window, 16, call.Token).AsTask();

        await call.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
        Assert.False(first.IsCompleted);
        var latest = cache.ReadLatestAsync(7L * Window, 16, TestContext.Current.CancellationToken).AsTask();
        held.Release();

        Assert.Null(await first);
        Assert.Equal(Expected(7L * Window, 16), await latest);
        Assert.Equal(new[] { 0L, 7L * Window }, held.Reads);
        Assert.Equal(1, held.MaximumConcurrentReads);
    }

    /// <summary>Draining waits for the read in flight and supersedes its request; the cache still serves later requests.</summary>
    [Fact]
    public async Task DrainWaitsForTheReadInFlight()
    {
        var held = new HeldByteSource(4L * Window);
        var cache = new ByteWindowCache(held);
        var pending = cache.ReadLatestAsync(0, 16, TestContext.Current.CancellationToken).AsTask();
        await held.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var drain = cache.DrainAsync();
        Assert.False(drain.IsCompleted);
        held.Release();
        await drain.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Null(await pending);
        Assert.True(cache.IsResident(0));
        Assert.Equal(Expected(3, 16), await cache.ReadLatestAsync(3, 16, TestContext.Current.CancellationToken));
        Assert.Single(held.Reads);
    }

    /// <summary>
    ///     Requests outside the source or above 64 KiB are rejected; a request past the end is short and reads only the
    ///     bytes that exist; one at the end returns no bytes and reads nothing.
    /// </summary>
    [Fact]
    public async Task RequestsAreCheckedAndCutAtTheEnd()
    {
        await using var probe = new ByteSourceProbe(100);
        var cache = new ByteWindowCache(probe);

        Assert.Throws<ArgumentNullException>(() => new ByteWindowCache(null!));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await cache.ReadLatestAsync(-1, 1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await cache.ReadLatestAsync(101, 1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await cache.ReadLatestAsync(0, -1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await cache.ReadLatestAsync(0, Window + 1, TestContext.Current.CancellationToken));
        Assert.Empty((await cache.ReadLatestAsync(100, 16, TestContext.Current.CancellationToken))!);
        Assert.Empty(probe.Reads);

        Assert.Equal(Expected(95, 5), await cache.ReadLatestAsync(95, 64, TestContext.Current.CancellationToken));
        Assert.Equal((0L, 100), Assert.Single(probe.Reads));
        Assert.Equal(100, cache.ResidentBytes);
    }

    /// <summary>Reads windows 0 to 3, then 100 to 111, then a byte in window 4.</summary>
    /// <param name="source">The source to cache.</param>
    /// <returns>The filled cache.</returns>
    private static async Task<ByteWindowCache> FillThenReadWindowFourAsync(IByteSource source)
    {
        var cache = new ByteWindowCache(source);
        for (var window = 0; window <= 3; window++)
        {
            await cache.ReadLatestAsync((long)window * Window, 1, TestContext.Current.CancellationToken);
        }

        for (var window = 100; window <= 111; window++)
        {
            await cache.ReadLatestAsync((long)window * Window, 1, TestContext.Current.CancellationToken);
        }

        Assert.Equal(16, cache.ResidentWindows);
        await cache.ReadLatestAsync(4L * Window, 1, TestContext.Current.CancellationToken);
        Assert.Equal(16, cache.ResidentWindows);
        return cache;
    }

    /// <summary>The synthetic bytes for a range, worked from the offsets alone.</summary>
    /// <param name="offset">The first offset.</param>
    /// <param name="count">How many bytes.</param>
    /// <returns>Byte i is (offset + i) mod 251.</returns>
    private static byte[] Expected(long offset, int count)
    {
        var bytes = new byte[count];
        for (var index = 0; index < count; index++)
        {
            bytes[index] = (byte)((offset + index) % 251);
        }

        return bytes;
    }
}
