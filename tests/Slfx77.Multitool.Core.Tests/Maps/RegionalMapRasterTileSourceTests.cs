// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Checks the regional producer's actual tile packing, source drainage and final pixel ownership.</summary>
/// <remarks>The small ramp is an ownership/packing fixture, not an oracle for game background decoding.</remarks>
public sealed class RegionalMapRasterTileSourceTests
{
    private const int TileSize = 256;
    private const int TileBytes = TileSize * TileSize * 4;

    /// <summary>
    ///     Supplies only the exact regional callback and preserves native-density bounds with transparent right/bottom
    ///     padding.
    /// </summary>
    /// <returns>Completion after borrowed pixels remain independent of original source retirement.</returns>
    [Fact]
    public async Task BorrowedEdgeTileUsesOnlyRegionalPixelsAndNativeBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new RampSource(257, 259, token);
        var input = new CountingInput();
        await using var tiles =
            new RegionalMapRasterTileSource(source.Width, source.Height, 7, source.RenderRegion, () => input);

        var raster = await tiles.LoadTileAsync(new MapTileKey(0, 1, 1), token);

        Assert.NotNull(raster);
        Assert.Equal(7, tiles.Generation);
        Assert.Equal(257, tiles.Width);
        Assert.Equal(259, tiles.Height);
        var level = Assert.Single(tiles.Levels);
        Assert.Equal(1d, level.PixelsPerMapUnit);
        Assert.Equal(2, level.ColumnCount);
        Assert.Equal(2, level.RowCount);
        Assert.Equal(new MapRectangle(256, 256, 256, 256), raster.Bounds);
        Assert.Equal(MapRasterAlpha.Straight, raster.Alpha);
        Assert.Equal(256, raster.Image.Width);
        Assert.Equal(256, raster.Image.Height);
        AssertPixel(raster, 0, 0, 0, 0, 23, 255);
        AssertPixel(raster, 0, 2, 0, 2, 23, 255);
        AssertPixel(raster, 1, 0, 0, 0, 0, 0);
        AssertPixel(raster, 0, 3, 0, 0, 0, 0);
        AssertPixel(raster, 255, 255, 0, 0, 0, 0);
        Assert.Equal((256, 256, 256, 256), source.LastRectangle);
        Assert.Equal(1, source.RegionCalls);
        Assert.Equal(1, input.Attempts);
        Assert.True(input.Released);

        await tiles.DisposeAsync();

        AssertPixel(raster, 0, 2, 0, 2, 23, 255);
        Assert.Equal(1, input.Attempts);
    }

    /// <summary>Transfers the caller's exact logical prefix while source disposal cannot reclaim published rental memory.</summary>
    /// <returns>Completion after the receiving consumer alone returns its original owner exactly once.</returns>
    [Fact]
    public async Task PublishedRentalOutlivesSourceAndOnlyItsConsumerReturnsIt()
    {
        var source = new RampSource(2, 2, TestContext.Current.CancellationToken);
        var input = new CountingInput();
        using var pool = new CountingPool();
        await using var tiles =
            new RegionalMapRasterTileSource(source.Width, source.Height, 4, source.RenderRegion, () => input);
        using var lease = await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool,
            TestContext.Current.CancellationToken);

        Assert.NotNull(lease);
        var rental = Assert.IsType<CountingRental>(pool.LastRental);
        Assert.Equal(TileBytes, lease.Raster.Image.Pixels.Length);
        Assert.True(MemoryMarshal.TryGetArray(lease.Raster.Image.Pixels, out var storage));
        Assert.Same(rental.Storage, storage.Array);
        Assert.Equal(0, storage.Offset);
        Assert.Equal(TileBytes, storage.Count);
        AssertPixel(lease.Raster, 1, 1, 1, 1, 23, 255);
        AssertPixel(lease.Raster, 2, 0, 0, 0, 0, 0);
        Assert.All(rental.Storage.Skip(TileBytes), value => Assert.Equal(0xCC, value));
        Assert.True(input.Released);

        await tiles.DisposeAsync();

        Assert.Equal(1, pool.Rents);
        Assert.Equal(0, pool.Disposals);
        Assert.Equal(0, rental.ReturnAttempts);
        AssertPixel(lease.Raster, 1, 1, 1, 1, 23, 255);
        lease.Dispose();
        lease.Dispose();
        Assert.Equal(1, rental.ReturnAttempts);
        Assert.Equal(1, rental.Returns);
        Assert.Throws<ObjectDisposedException>(() => lease.Raster);
    }

    /// <summary>Rejects source/request pre-cancellation and invalid tile domains before source acquisition or pool rental.</summary>
    /// <returns>Completion after every rejected admission leaves both borrowed resources untouched.</returns>
    [Fact]
    public async Task CanceledAndInvalidRequestsNeverAcquireOrRent()
    {
        var token = TestContext.Current.CancellationToken;
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        await canceled.CancelAsync();
        var source = new RampSource(2, 2, token);
        var acquired = 0;
        using var pool = new CountingPool();

        // Counts source admission and returns one independent original prerequisite.
        // <summary>Atomically counts source acquisition and creates a fresh prerequisite owner for the invalid-request admission test.</summary>
        // <returns>An independently tracked input owner if unexpected acquisition occurs.</returns>
        IAsyncDisposable Acquire()
        {
            Interlocked.Increment(ref acquired);
            return new CountingInput();
        }

        await using var tiles =
            new RegionalMapRasterTileSource(source.Width, source.Height, 1, source.RenderRegion, Acquire);
        await using var canceledSource = new RegionalMapRasterTileSource(source.Width, source.Height, 1,
            source.RenderRegion,
            Acquire, canceled.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, canceled.Token);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await canceledSource.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token);
        });
        MapTileKey[] invalid = [new(1, 0, 0), new(0, 1, 0), new(0, 0, -1)];
        foreach (var key in invalid)
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>("key",
                async () => { await tiles.LoadTileLeaseAsync(key, pool, token); });
        }

        Assert.Equal(0, acquired);
        Assert.Equal(0, pool.Rents);
        Assert.Equal(0, source.RegionCalls);
    }

    /// <summary>
    ///     Stops new admissions immediately but retains the source and unpublished rental until the admitted synchronous
    ///     worker exits.
    /// </summary>
    /// <returns>
    ///     Completion after barrier release proves cancellation, source retirement and rental return precede successful
    ///     shutdown.
    /// </returns>
    [Fact]
    public async Task ShutdownWaitsForAdmittedRegionalWorkerBeforeSourceRetirement()
    {
        var token = TestContext.Current.CancellationToken;
        using var release = new ManualResetEventSlim();
        var source = new RampSource(2, 2, token) { Release = release };
        var input = new CountingInput();
        using var pool = new CountingPool();
        await using var tiles =
            new RegionalMapRasterTileSource(source.Width, source.Height, 1, source.RenderRegion, () => input);
        // Convert the ValueTask exactly once; completion checks and waits use only the resulting Task.
#pragma warning disable S5034
        var load = tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token).AsTask();
#pragma warning restore S5034
        Task? shutdown = null;
        try
        {
            await source.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            shutdown = tiles.DisposeAsync().AsTask();
            Assert.False(shutdown.IsCompleted);
            Assert.False(load.IsCompleted);
            Assert.Equal(0, input.Attempts);
            Assert.Equal(0, Assert.IsType<CountingRental>(pool.LastRental).ReturnAttempts);
            await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            {
                await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token);
            });
        }
        finally
        {
            release.Set();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await load.WaitAsync(TimeSpan.FromSeconds(10), token);
        });
        Assert.NotNull(shutdown);
        await shutdown.WaitAsync(TimeSpan.FromSeconds(10), token);
        Assert.True(source.RegionExited);
        Assert.True(input.Released);
        Assert.Equal(1, input.Attempts);
        Assert.Equal(1, Assert.IsType<CountingRental>(pool.LastRental).Returns);
        Assert.False(tiles.HasPendingCleanup);
    }

    /// <summary>Retiring a source generation prevents publication while its linked callbacks are still queued.</summary>
    /// <param name="pooled">Whether to borrow the final tile buffer from a pool.</param>
    /// <returns>Completion after the source lease and any tile rental have been released.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetiredGenerationCannotPublishWhileCancellationCallbacksArePending(bool pooled)
    {
        var deadline = TestContext.Current.CancellationToken;
        using var generation = new CancellationTokenSource();
        using var releaseCallback = new ManualResetEventSlim();
        using var pool = new CountingPool();
        var input = new GatedInput();
        var source = new RampSource(2, 2, deadline);
        await using var tiles = new RegionalMapRasterTileSource(2, 2, 1, source.RenderRegion, () => input, generation.Token);
        var key = new MapTileKey(0, 0, 0);
        async Task LoadAsync()
        {
            if (pooled)
            {
                using var lease = await tiles.LoadTileLeaseAsync(key, pool, deadline);
            }
            else
            {
                await tiles.LoadTileAsync(key, deadline);
            }
        }

        var load = LoadAsync();
        Task? cancel = null;
        try
        {
            await input.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), deadline);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = generation.Token.Register(() =>
            {
                entered.TrySetResult();
                releaseCallback.Wait(TimeSpan.FromSeconds(10), deadline);
            });
            cancel = generation.CancelAsync();
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), deadline);
                input.Release.TrySetResult();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load.WaitAsync(TimeSpan.FromSeconds(10), deadline));
            }
            finally
            {
                releaseCallback.Set();
            }
        }
        finally
        {
            input.Release.TrySetResult();
            releaseCallback.Set();
            if (cancel is not null)
            {
                await cancel.WaitAsync(TimeSpan.FromSeconds(10), deadline);
            }
        }

        Assert.True(input.Released);
        if (pooled)
        {
            Assert.Equal(1, Assert.IsType<CountingRental>(pool.LastRental).Returns);
        }
    }

    /// <summary>
    ///     Preserves the original rendering and source-cleanup errors while an actual Shared input owner retries only its
    ///     failed prerequisite.
    /// </summary>
    /// <returns>Completion after two explicit shutdown attempts settle the retained owner without decoding again.</returns>
    [Fact]
    public async Task RenderAndSourceCleanupFailuresRetainOriginalOwnerForRetry()
    {
        var renderFailure = new InvalidDataException("Original regional render failed.");
        var source = new RampSource(2, 2, TestContext.Current.CancellationToken) { Failure = renderFailure };
        var input = new CountingInput(2);
        var originalOwner = new MediaInputOwner(input);
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(source.Width, source.Height, 1, source.RenderRegion,
            () => originalOwner);

        var failure = await Assert.ThrowsAsync<AggregateException>(async () =>
        {
            await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool,
                TestContext.Current.CancellationToken);
        });

        Assert.Collection(failure.InnerExceptions, error => Assert.Same(renderFailure, error),
            error => Assert.Same(input.Failure, error));
        Assert.Equal(1, input.Attempts);
        Assert.True(tiles.HasPendingCleanup);
        Assert.Equal(1, Assert.IsType<CountingRental>(pool.LastRental).Returns);
        var retryFailure = await Assert.ThrowsAsync<IOException>(async () => { await tiles.DisposeAsync(); });
        Assert.Same(input.Failure, retryFailure);
        Assert.Equal(2, input.Attempts);
        Assert.True(tiles.HasPendingCleanup);

        await tiles.DisposeAsync();

        Assert.Equal(3, input.Attempts);
        Assert.True(input.Released);
        Assert.False(tiles.HasPendingCleanup);
        Assert.Equal(1, source.RegionCalls);
        Assert.Same(renderFailure, failure.InnerExceptions[0]);
    }

    /// <summary>
    ///     Retains an unpublished throwing pool owner for explicit cleanup retry without repeating its completed source
    ///     retirement or failed render.
    /// </summary>
    /// <returns>Completion after the same original rental is returned and no partial lease was published.</returns>
    [Fact]
    public async Task UnpublishedRentalCleanupFailureRetainsOnlyItsOriginalBuffer()
    {
        var renderFailure = new InvalidDataException("Original regional render failed.");
        var source = new RampSource(2, 2, TestContext.Current.CancellationToken) { Failure = renderFailure };
        var input = new CountingInput();
        using var pool = new CountingPool(2);
        await using var tiles =
            new RegionalMapRasterTileSource(source.Width, source.Height, 1, source.RenderRegion, () => input);

        var failure = await Assert.ThrowsAsync<AggregateException>(async () =>
        {
            await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool,
                TestContext.Current.CancellationToken);
        });

        var rental = Assert.IsType<CountingRental>(pool.LastRental);
        Assert.Collection(failure.InnerExceptions, error => Assert.Same(renderFailure, error),
            error => Assert.Same(rental.Failure, error));
        Assert.Equal(1, rental.ReturnAttempts);
        Assert.Equal(0, rental.Returns);
        Assert.True(input.Released);
        Assert.True(tiles.HasPendingCleanup);
        var retryFailure = await Assert.ThrowsAsync<IOException>(async () => { await tiles.DisposeAsync(); });
        Assert.Same(rental.Failure, retryFailure);
        Assert.Equal(2, rental.ReturnAttempts);
        Assert.True(tiles.HasPendingCleanup);

        await tiles.DisposeAsync();

        Assert.Equal(3, rental.ReturnAttempts);
        Assert.Equal(1, rental.Returns);
        Assert.Equal(1, input.Attempts);
        Assert.Equal(1, source.RegionCalls);
        Assert.False(tiles.HasPendingCleanup);
    }

    /// <summary>
    ///     Cancellation of the retained source during decoding prevents publication and returns its unpublished pixels
    ///     only after the worker exits.
    /// </summary>
    /// <returns>Completion after a canceled source rejects later requests without new rentals or source access.</returns>
    [Fact]
    public async Task SourceCancellationDuringWorkerNeverPublishesPartialTile()
    {
        var token = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var release = new ManualResetEventSlim();
        var source = new RampSource(2, 2, token) { Release = release };
        var input = new CountingInput();
        var acquired = 0;
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(source.Width, source.Height, 1, source.RenderRegion,
            () =>
            {
                Interlocked.Increment(ref acquired);
                return input;
            }, cancellation.Token);
        var load = tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token).AsTask();
        try
        {
            await source.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            await cancellation.CancelAsync();
            Assert.False(load.IsCompleted);
            Assert.Equal(0, input.Attempts);
        }
        finally
        {
            release.Set();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await load.WaitAsync(TimeSpan.FromSeconds(10), token);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token);
        });
        await tiles.DisposeAsync();

        Assert.True(source.RegionExited);
        Assert.True(input.Released);
        Assert.Equal(1, acquired);
        Assert.Equal(1, source.RegionCalls);
        Assert.Equal(1, pool.Rents);
        Assert.Equal(1, Assert.IsType<CountingRental>(pool.LastRental).Returns);
    }

    /// <summary>Keeps local pixel offsets separate from nonzero map placement and a non-square, reduced-density tile.</summary>
    /// <returns>Completion after the final 512-by-128 edge rental retains its exact bytes and map bounds.</returns>
    [Fact]
    public async Task DeclaredLevelPreservesPlacementDensityAnd512PixelEdge()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new RampSource(513, 129, token);
        var input = new CountingInput();
        var level = new MapTileLevel(new MapPoint(-100, 75), 1024, 512, 512, 128, 0, 0, 2, 2);
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(source.Width, source.Height, 19, level,
            MapRasterAlpha.Premultiplied, (left, top, width, height, pixels, cancellation) =>
            {
                source.RenderRegion(left, top, width, height, pixels, cancellation);
                return true;
            }, () => input);

        using var lease = await tiles.LoadTileLeaseAsync(new MapTileKey(0, 1, 1), pool, token);

        Assert.NotNull(lease);
        Assert.Equal(19, tiles.Generation);
        Assert.Same(level, Assert.Single(tiles.Levels));
        Assert.Equal(.25, level.PixelsPerMapUnit);
        Assert.Equal(0, tiles.SelectLevel(.5));
        Assert.Equal((512, 128, 512, 128), source.LastRectangle);
        Assert.Equal(new MapRectangle(924, 587, 1024, 512), lease.Raster.Bounds);
        Assert.Equal(512, lease.Raster.Image.Width);
        Assert.Equal(128, lease.Raster.Image.Height);
        Assert.Equal(MapRasterAlpha.Premultiplied, lease.Raster.Alpha);
        Assert.Equal(new byte[] { 0, 128, 23, 255, 0, 0, 0, 0 }, lease.Raster.Image.Pixels[..8].ToArray());
        Assert.All(lease.Raster.Image.Pixels[8..].ToArray(), value => Assert.Equal(0, value));
        var rental = Assert.IsType<CountingRental>(pool.LastRental);
        Assert.True(MemoryMarshal.TryGetArray(lease.Raster.Image.Pixels, out var storage));
        Assert.Same(rental.Storage, storage.Array);
        Assert.Equal(512 * 128 * 4, storage.Count);
        Assert.All(rental.Storage.Skip(storage.Count), value => Assert.Equal(0xCC, value));
        Assert.Equal(1, input.Attempts);
        await tiles.DisposeAsync();
        Assert.Equal(0, rental.ReturnAttempts);
        lease.Dispose();
        Assert.Equal(1, rental.Returns);
    }

    /// <summary>Retains each declared alpha convention and literal bytes without multiplying or unpremultiplying colors.</summary>
    /// <param name="alpha">The caller's declared byte convention.</param>
    /// <param name="opacity">The actual literal alpha byte, opaque only for the Opaque convention.</param>
    /// <returns>Completion after both borrowed and pooled paths preserve the original logical prefix.</returns>
    [Theory]
    [InlineData(MapRasterAlpha.Straight, (byte)128)]
    [InlineData(MapRasterAlpha.Premultiplied, (byte)128)]
    [InlineData(MapRasterAlpha.Opaque, (byte)255)]
    public async Task DeclaredAlphaPreservesLiteralBytes(MapRasterAlpha alpha, byte opacity)
    {
        var level = new MapTileLevel(new MapPoint(3, -4), 8, 2, 2, 1, 0, 0, 1, 1);
        byte[] expected = [50, 30, 10, opacity, 12, 14, 16, opacity];
        var inputs = new List<CountingInput>();
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(2, 1, 3, level, alpha,
            (_, _, _, _, pixels, _) =>
            {
                expected.AsMemory().CopyTo(pixels);
                return true;
            }, () =>
            {
                var input = new CountingInput();
                inputs.Add(input);
                return input;
            });
        var token = TestContext.Current.CancellationToken;

        var borrowed = await tiles.LoadTileAsync(new MapTileKey(0, 0, 0), token);
        using var lease = await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token);

        Assert.NotNull(borrowed);
        Assert.NotNull(lease);
        Assert.Equal(alpha, borrowed.Alpha);
        Assert.Equal(alpha, lease.Raster.Alpha);
        Assert.Equal(expected, borrowed.Image.Pixels.ToArray());
        Assert.Equal(expected, lease.Raster.Image.Pixels.ToArray());
        Assert.Equal(new MapRectangle(3, -4, 8, 2), borrowed.Bounds);
        Assert.Equal(borrowed.Bounds, lease.Raster.Bounds);
        Assert.Equal(2, inputs.Count);
        Assert.All(inputs, input => Assert.Equal(1, input.Attempts));
    }

    /// <summary>
    ///     Rejects signed grids, short coverage, overflow, invalid placement and contradictory alpha before inputs are
    ///     used.
    /// </summary>
    [Fact]
    public void InvalidDeclaredLevelsNeverAcquireInputsOrRender()
    {
        var acquired = 0;
        var rendered = 0;
        Func<int, int, int, int, Memory<byte>, CancellationToken, bool> render = (_, _, _, _, _, _) =>
        {
            rendered++;
            return true;
        };

        // Counts unexpected source admission without sharing a lease between requests.
        // <summary>Counts unexpected source acquisition and creates a fresh prerequisite owner for declared-level validation.</summary>
        // <returns>An independent input owner rather than a lease shared across requests.</returns>
        IAsyncDisposable Acquire()
        {
            acquired++;
            return new CountingInput();
        }

        (MapTileLevel Level, int Width, int Height)[] invalid =
        [
            (new MapTileLevel(new MapPoint(0, 0), 256, 256, 256, 256, 1, 0, 1, 1), 1, 1),
            (new MapTileLevel(new MapPoint(0, 0), 256, 256, 256, 256, 0, -1, 1, 1), 1, 1),
            (new MapTileLevel(new MapPoint(0, 0), 256, 256, 256, 256, 0, 0, 1, 1), 257, 1),
            (new MapTileLevel(new MapPoint(0, 0), 256, 256, 256, 256, 0, 0, 1, 1), 1, 257),
            (new MapTileLevel(new MapPoint(0, 0), 1, 1, 256, 1, 0, 0, int.MaxValue, 1), 1, 1),
            (new MapTileLevel(new MapPoint(0, 0), 1, 1, 1, 256, 0, 0, 1, int.MaxValue), 1, 1),
            (new MapTileLevel(new MapPoint(double.MaxValue, 0), 1, 1, 256, 256, 0, 0, 2, 2), 1, 1),
            (new MapTileLevel(new MapPoint(0, 0), double.MaxValue, 256, 256, 256, 0, 0, 2, 2), 1, 1)
        ];
        foreach (var (level, width, height) in invalid)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RegionalMapRasterTileSource(width, height, 1,
                level, MapRasterAlpha.Straight, render, Acquire));
        }

        var valid = new MapTileLevel(new MapPoint(0, 0), 256, 256, 256, 256, 0, 0, 2, 2);
        Assert.Throws<ArgumentOutOfRangeException>("alpha", () => new RegionalMapRasterTileSource(257, 257, 1,
            valid, (MapRasterAlpha)99, render, Acquire));
        Assert.Throws<ArgumentOutOfRangeException>("alpha", () => new RegionalMapRasterTileSource(257, 257, 1,
            valid, MapRasterAlpha.Opaque, render, Acquire));
        Assert.Throws<ArgumentOutOfRangeException>("width", () => new RegionalMapRasterTileSource(0, 257, 1,
            valid, MapRasterAlpha.Straight, render, Acquire));
        Assert.Throws<ArgumentNullException>("level", () => new RegionalMapRasterTileSource(257, 257, 1,
            null!, MapRasterAlpha.Straight, render, Acquire));
        Assert.Throws<ArgumentNullException>("renderRegion", () => new RegionalMapRasterTileSource(257, 257, 1,
            valid, MapRasterAlpha.Straight, null!, Acquire));
        Assert.Throws<ArgumentNullException>("acquireSourceLease", () => new RegionalMapRasterTileSource(257, 257, 1,
            valid, MapRasterAlpha.Straight, render, null!));
        Assert.Equal(0, acquired);
        Assert.Equal(0, rendered);
    }

    /// <summary>Returns no raster on either API only after the original source and any unpublished rental have retired.</summary>
    /// <returns>Completion after an empty decision never transfers pixels to a consumer.</returns>
    [Fact]
    public async Task EmptyRegionReleasesOriginalSourceAndUnpublishedRental()
    {
        var level = new MapTileLevel(new MapPoint(-2, 3), 8, 4, 4, 2, 0, 0, 1, 1);
        var inputs = new List<CountingInput>();
        var renders = 0;
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(4, 2, 1, level, MapRasterAlpha.Premultiplied,
            (_, _, _, _, _, _) =>
            {
                renders++;
                return false;
            }, () =>
            {
                var input = new CountingInput();
                inputs.Add(input);
                return input;
            });
        var token = TestContext.Current.CancellationToken;

        Assert.Null(await tiles.LoadTileAsync(new MapTileKey(0, 0, 0), token));
        Assert.Null(await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token));

        Assert.Equal(2, renders);
        Assert.Equal(2, inputs.Count);
        Assert.All(inputs, input => Assert.True(input.Released));
        var rental = Assert.IsType<CountingRental>(pool.LastRental);
        Assert.Equal(1, rental.ReturnAttempts);
        Assert.Equal(1, rental.Returns);
        Assert.Equal(0, pool.Disposals);
        Assert.False(tiles.HasPendingCleanup);
        await tiles.DisposeAsync();
        Assert.Equal(1, rental.ReturnAttempts);
    }

    /// <summary>Even an empty tile remains pending until asynchronous release of its exact source lease completes.</summary>
    /// <returns>Completion after the original source drains before null and rental retirement become observable.</returns>
    [Fact]
    public async Task EmptyResultWaitsForOriginalSourceRelease()
    {
        var token = TestContext.Current.CancellationToken;
        var level = new MapTileLevel(new MapPoint(0, 0), 1, 1, 1, 1, 0, 0, 1, 1);
        var input = new GatedInput();
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(1, 1, 1, level, MapRasterAlpha.Straight,
            (_, _, _, _, _, _) => false, () => input);
        // Convert once; the barrier and completion checks below use only the resulting Task.
#pragma warning disable S5034
        var load = tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, token).AsTask();
#pragma warning restore S5034
        try
        {
            await input.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            Assert.False(load.IsCompleted);
            Assert.True(tiles.HasPendingCleanup);
            Assert.Equal(0, Assert.IsType<CountingRental>(pool.LastRental).ReturnAttempts);
        }
        finally
        {
            input.Release.TrySetResult();
        }

        Assert.Null(await load.WaitAsync(TimeSpan.FromSeconds(10), token));
        Assert.True(input.Released);
        Assert.Equal(1, input.Attempts);
        Assert.Equal(1, Assert.IsType<CountingRental>(pool.LastRental).Returns);
        Assert.False(tiles.HasPendingCleanup);
    }

    /// <summary>A throwing empty-output rental is registered once and retried only by explicit shutdown attempts.</summary>
    /// <returns>Completion after the same original buffer retires without repeated rendering or source release.</returns>
    [Fact]
    public async Task EmptyRentalFailureHasOneInitialAttemptAndRetainsOriginalOwner()
    {
        var level = new MapTileLevel(new MapPoint(0, 0), 1, 1, 1, 1, 0, 0, 1, 1);
        var input = new CountingInput();
        var renders = 0;
        using var pool = new CountingPool(2);
        await using var tiles = new RegionalMapRasterTileSource(1, 1, 1, level, MapRasterAlpha.Straight,
            (_, _, _, _, _, _) =>
            {
                renders++;
                return false;
            }, () => input);
        var failure = await Assert.ThrowsAsync<IOException>(async () =>
        {
            await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, TestContext.Current.CancellationToken);
        });
        var rental = Assert.IsType<CountingRental>(pool.LastRental);
        Assert.Same(rental.Failure, failure);
        Assert.Equal(1, rental.ReturnAttempts);
        Assert.Equal(0, rental.Returns);
        Assert.True(tiles.HasPendingCleanup);
        var retry = await Assert.ThrowsAsync<IOException>(async () => { await tiles.DisposeAsync(); });
        Assert.Same(failure, retry);
        Assert.Equal(2, rental.ReturnAttempts);
        Assert.True(tiles.HasPendingCleanup);

        await tiles.DisposeAsync();

        Assert.Equal(3, rental.ReturnAttempts);
        Assert.Equal(1, rental.Returns);
        Assert.Equal(1, input.Attempts);
        Assert.Equal(1, renders);
        Assert.False(tiles.HasPendingCleanup);
    }

    /// <summary>A false render decision cannot conceal failed source retirement or leak the unpublished buffer.</summary>
    /// <returns>Completion after explicit retry releases only the original failed source.</returns>
    [Fact]
    public async Task EmptyRegionSourceFailureRemainsAnError()
    {
        var level = new MapTileLevel(new MapPoint(0, 0), 1, 1, 1, 1, 0, 0, 1, 1);
        var input = new CountingInput(1);
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(1, 1, 1, level, MapRasterAlpha.Straight,
            (_, _, _, _, _, _) => false, () => input);

        var failure = await Assert.ThrowsAsync<IOException>(async () =>
        {
            await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, TestContext.Current.CancellationToken);
        });

        Assert.Same(input.Failure, failure);
        Assert.Equal(1, input.Attempts);
        var rental = Assert.IsType<CountingRental>(pool.LastRental);
        Assert.Equal(1, rental.Returns);
        Assert.True(tiles.HasPendingCleanup);
        await tiles.DisposeAsync();
        Assert.True(input.Released);
        Assert.Equal(2, input.Attempts);
        Assert.Equal(1, rental.ReturnAttempts);
        Assert.False(tiles.HasPendingCleanup);
    }

    /// <summary>Cancellation from a false callback still fails the request after source retirement instead of returning null.</summary>
    /// <returns>Completion after the original unpublished buffer is returned once.</returns>
    [Fact]
    public async Task EmptyDecisionCannotOverrideCancellation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var level = new MapTileLevel(new MapPoint(0, 0), 1, 1, 1, 1, 0, 0, 1, 1);
        var input = new CountingInput();
        using var pool = new CountingPool();
        await using var tiles = new RegionalMapRasterTileSource(1, 1, 1, level, MapRasterAlpha.Straight,
            (_, _, _, _, _, _) =>
            {
                cancellation.Cancel();
                return false;
            }, () => input, cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await tiles.LoadTileLeaseAsync(new MapTileKey(0, 0, 0), pool, TestContext.Current.CancellationToken);
        });

        Assert.True(input.Released);
        Assert.Equal(1, input.Attempts);
        Assert.Equal(1, Assert.IsType<CountingRental>(pool.LastRental).Returns);
        Assert.False(tiles.HasPendingCleanup);
    }

    /// <summary>Checks one literal top-left-origin RGBA pixel without constructing another tile-sized image.</summary>
    /// <param name="raster">The actual producer result.</param>
    /// <param name="x">The tile-local column.</param>
    /// <param name="y">The tile-local row.</param>
    /// <param name="red">Expected red byte.</param>
    /// <param name="green">Expected green byte.</param>
    /// <param name="blue">Expected blue byte.</param>
    /// <param name="alpha">Expected alpha byte.</param>
    private static void AssertPixel(MapRaster raster, int x, int y, byte red, byte green, byte blue, byte alpha)
    {
        Assert.Equal(new[] { red, green, blue, alpha },
            raster.Image.Pixels.Slice((y * TileSize + x) * 4, 4).ToArray());
    }

    /// <summary>A literal regional callback with no whole-image rendering API or game-specific interface.</summary>
    /// <param name="sourceWidth">Original unpadded pixel width.</param>
    /// <param name="sourceHeight">Original unpadded pixel height.</param>
    /// <param name="testToken">The test deadline, independent of source/adapter cancellation during a barrier.</param>
    private sealed class RampSource(int sourceWidth, int sourceHeight, CancellationToken testToken)
    {
        /// <summary>Gets the original unpadded pixel width.</summary>
        internal int Width => sourceWidth;

        /// <summary>Gets the original unpadded pixel height.</summary>
        internal int Height => sourceHeight;

        /// <summary>Gets completed regional request admissions.</summary>
        internal int RegionCalls { get; private set; }

        /// <summary>Gets the exact native-pixel rectangle passed to the source.</summary>
        internal (int Left, int Top, int Width, int Height) LastRectangle { get; private set; }

        /// <summary>Signals worker entry without sleeping or polling.</summary>
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets an optional borrowed barrier controlled by the test.</summary>
        internal ManualResetEventSlim? Release { get; init; }

        /// <summary>Gets the original rendering error to propagate after admission.</summary>
        internal Exception? Failure { get; init; }

        /// <summary>Gets whether every admitted synchronous rendering callback has exited.</summary>
        internal bool RegionExited { get; private set; }

        /// <summary>Fills the exact packed tile with a literal coordinate ramp and transparent right/bottom padding.</summary>
        public void RenderRegion(int left, int top, int width, int height,
            Memory<byte> destination, CancellationToken token = default)
        {
            RegionCalls++;
            LastRectangle = (left, top, width, height);
            Entered.TrySetResult();
            try
            {
                if (Release is { } release && !release.Wait(TimeSpan.FromSeconds(10), testToken))
                {
                    throw new TimeoutException("The bounded regional test barrier was not released.");
                }

                token.ThrowIfCancellationRequested();
                if (Failure is { } failure)
                {
                    throw failure;
                }

                Assert.Equal(checked(width * height * 4), destination.Length);
                var pixels = destination.Span;
                pixels.Clear();
                for (var y = 0; y < height && top + y < sourceHeight; y++)
                {
                    token.ThrowIfCancellationRequested();
                    for (var x = 0; x < width && left + x < sourceWidth; x++)
                    {
                        var offset = (y * width + x) * 4;
                        pixels[offset] = (byte)((left + x) & 255);
                        pixels[offset + 1] = (byte)((top + y) & 255);
                        pixels[offset + 2] = 23;
                        pixels[offset + 3] = 255;
                    }
                }
            }
            finally
            {
                RegionExited = true;
            }
        }
    }

    /// <summary>Holds one real asynchronous source release behind a test-controlled barrier.</summary>
    private sealed class GatedInput : IAsyncDisposable
    {
        /// <summary>Signals the initial source cleanup attempt.</summary>
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Permits the test to complete that original release without polling.</summary>
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets initial and explicit cleanup attempts.</summary>
        internal int Attempts { get; private set; }

        /// <summary>Gets whether the controlled source release completed.</summary>
        internal bool Released { get; private set; }

        /// <summary>Waits for the caller's release signal before recording actual prerequisite retirement.</summary>
        /// <returns>Completion only after the original prerequisite has retired.</returns>
        public async ValueTask DisposeAsync()
        {
            Attempts++;
            Entered.TrySetResult();
            await Release.Task;
            Released = true;
        }
    }

    /// <summary>Observes original prerequisite release and injects a bounded number of actual cleanup failures.</summary>
    /// <param name="failures">How many release attempts fail before the original input retires.</param>
    private sealed class CountingInput(int failures = 0) : IAsyncDisposable
    {
        /// <summary>Gets the exact original cleanup failure instance.</summary>
        internal IOException Failure { get; } = new("Original source cleanup failed.");

        /// <summary>Gets every explicit retirement attempt.</summary>
        internal int Attempts { get; private set; }

        /// <summary>Gets whether the original prerequisite really retired.</summary>
        internal bool Released { get; private set; }

        /// <summary>Returns a fresh completion for the original prerequisite's current retirement attempt.</summary>
        public ValueTask DisposeAsync()
        {
            Attempts++;
            if (Attempts <= failures)
            {
                return ValueTask.FromException(Failure);
            }

            Released = true;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Supplies an oversized sentinel-filled final rental and never reclaims it when the borrowed pool facade closes.</summary>
    /// <param name="failures">Failures injected into the original rental's return attempts.</param>
    private sealed class CountingPool(int failures = 0) : MemoryPool<byte>
    {
        /// <summary>Gets the normal pool contract's admission limit.</summary>
        public override int MaxBufferSize => int.MaxValue;

        /// <summary>Gets successful rental requests.</summary>
        internal int Rents { get; private set; }

        /// <summary>Gets explicit disposal of the borrowed allocator.</summary>
        internal int Disposals { get; private set; }

        /// <summary>Gets the one actual rental used by the focused request.</summary>
        internal CountingRental? LastRental { get; private set; }

        /// <summary>Creates the final physical owner with extra bytes outside its logical image prefix.</summary>
        public override IMemoryOwner<byte> Rent(int minBufferSize = -1)
        {
            Rents++;
            LastRental = new CountingRental(checked(minBufferSize + 37), failures);
            return LastRental;
        }

        /// <summary>Closes only the borrowed allocator facade, preserving outstanding consumer-owned rentals.</summary>
        protected override void Dispose(bool disposing)
        {
            Disposals++;
        }
    }

    /// <summary>Observes exactly which owner returns pixel storage and retains it through explicit failed-return retries.</summary>
    /// <param name="length">Physical buffer size including the sentinel suffix.</param>
    /// <param name="failures">Original return attempts that fail before actual release.</param>
    private sealed class CountingRental(int length, int failures) : IMemoryOwner<byte>
    {
        /// <summary>Gets the final physical storage, initialized to expose missing tile clearing.</summary>
        internal byte[] Storage { get; } = Enumerable.Repeat((byte)0xCC, length).ToArray();

        /// <summary>Gets the original pixel-owner cleanup error instance.</summary>
        internal IOException Failure { get; } = new("Original rental return failed.");

        /// <summary>Gets all explicit return attempts.</summary>
        internal int ReturnAttempts { get; private set; }

        /// <summary>Gets actual successful original-buffer returns.</summary>
        internal int Returns { get; private set; }

        /// <summary>Gets borrowed storage only while the original owner has not returned it.</summary>
        public Memory<byte> Memory
        {
            get
            {
                ObjectDisposedException.ThrowIf(Returns > 0, this);
                return Storage;
            }
        }

        /// <summary>Fails only the requested attempts, then records one real original-buffer return.</summary>
        public void Dispose()
        {
            ReturnAttempts++;
            // A throwing original owner is the failure fixture for retained cleanup and explicit retry.
#pragma warning disable S3877
            if (ReturnAttempts <= failures)
            {
                throw Failure;
            }
#pragma warning restore S3877
            Returns++;
        }
    }
}
