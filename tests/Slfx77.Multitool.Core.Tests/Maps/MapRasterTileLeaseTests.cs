// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Exercises transfer, borrowed views, invalid construction and one-time release without a native renderer.</summary>
public sealed class MapRasterTileLeaseTests
{
    /// <summary>Supplies a nonzero-origin placement independent of the pixel dimensions used by these lease tests.</summary>
    private static MapRectangle Bounds => new(-2, 7, 3, 4);

    /// <summary>
    ///     Checks all declared alpha modes preserve placement and expose only the logical image prefix of the original
    ///     array until one owner release.
    /// </summary>
    /// <param name="alpha">The supported alpha declaration to retain unchanged.</param>
    [Theory]
    [InlineData(MapRasterAlpha.Straight)]
    [InlineData(MapRasterAlpha.Premultiplied)]
    [InlineData(MapRasterAlpha.Opaque)]
    public void ExactLogicalPrefixRetainsPlacementAndDeclaredAlpha(MapRasterAlpha alpha)
    {
        byte[] pixels = [7, 31, 199, 255, 90, 180, 240, 85, 211, 212, 213];
        var owner = new TrackedOwner(pixels);
        using (var lease = new MapRasterTileLease(owner, 2, 1, Bounds, alpha))
        {
            Assert.Equal(0, owner.DisposeCount);
            Assert.Equal(1, owner.MemoryReads);
            Assert.Equal(2, lease.Raster.Image.Width);
            Assert.Equal(1, lease.Raster.Image.Height);
            Assert.Equal(Bounds, lease.Raster.Bounds);
            Assert.Equal(alpha, lease.Raster.Alpha);
            Assert.Equal(pixels[..8], lease.Raster.Image.Pixels.ToArray());
            Assert.True(MemoryMarshal.TryGetArray(lease.Raster.Image.Pixels, out var segment));
            Assert.Same(pixels, segment.Array);
            Assert.Equal(0, segment.Offset);
            Assert.Equal(8, segment.Count);
        }

        Assert.Equal(1, owner.DisposeCount);
    }

    /// <summary>Checks a custom memory manager remains the backing store for the logical pixel prefix without an array copy.</summary>
    [Fact]
    public void CustomNonArrayMemoryRemainsSupportedWithoutPayloadCopy()
    {
        using var memory = new NonArrayMemory([1, 2, 3, 4, 5, 6, 7, 8]);
        var owner = new TrackedOwner(memory.Memory);
        using var lease = new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight);
        Assert.False(MemoryMarshal.TryGetArray(lease.Raster.Image.Pixels, out _));
        Assert.Equal<byte>([1, 2, 3, 4], lease.Raster.Image.Pixels.ToArray());
        Assert.True(MemoryMarshal.TryGetMemoryManager<byte, NonArrayMemory>(lease.Raster.Image.Pixels,
            out var manager, out var start, out var length));
        Assert.Same(memory, manager);
        Assert.Equal(0, start);
        Assert.Equal(4, length);
    }

    /// <summary>Checks nonpositive image dimensions fail before reading or taking ownership of pixel storage.</summary>
    /// <param name="width">The candidate pixel width.</param>
    /// <param name="height">The candidate pixel height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void InvalidDimensionsDoNotReadOrAcquireOwner(int width, int height)
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapRasterTileLease(owner, width, height, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    /// <summary>Checks an overflowing image byte count fails before the owner is read or acquired.</summary>
    [Fact]
    public void ByteCountOverflowDoesNotReadOrAcquireOwner()
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<OverflowException>(() =>
            new MapRasterTileLease(owner, int.MaxValue, int.MaxValue, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    /// <summary>
    ///     Checks an image exceeding the map byte budget is refused while its tiny supplied owner remains unread and
    ///     caller-owned.
    /// </summary>
    [Fact]
    public void OverMapBudgetIsRejectedBeforeMemoryAccessOrLargeAllocation()
    {
        using var owner = new TrackedOwner(new byte[4]);
        var width = checked((int)(MapLimits.MaximumRasterBytes / 4 + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapRasterTileLease(owner, width, 1, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    /// <summary>Checks an uninitialized map rectangle is refused before memory access or ownership transfer.</summary>
    [Fact]
    public void DefaultRectangleDoesNotReadOrAcquireOwner()
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapRasterTileLease(owner, 1, 1, default, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    /// <summary>Checks undefined alpha values are refused before memory access or ownership transfer.</summary>
    /// <param name="alpha">The invalid numeric alpha declaration.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void UnknownAlphaDoesNotReadOrAcquireOwner(int alpha)
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MapRasterTileLease(owner, 1, 1, Bounds, (MapRasterAlpha)alpha));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    /// <summary>
    ///     Checks insufficient storage is reported against the owner argument after one memory read without acquiring
    ///     disposal ownership.
    /// </summary>
    [Fact]
    public void ShortStorageRemainsCallerOwned()
    {
        using var owner = new TrackedOwner(new byte[3]);
        var failure =
            Assert.Throws<ArgumentException>(() =>
                new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight));
        Assert.Equal("owner", failure.ParamName);
        Assert.Equal(1, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    /// <summary>Checks a missing pixel owner is rejected rather than constructing a lease.</summary>
    [Fact]
    public void NullOwnerIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new MapRasterTileLease(null!, 1, 1, Bounds, MapRasterAlpha.Straight));
    }

    /// <summary>Checks an exception from the owner memory getter propagates without transferring disposal ownership.</summary>
    [Fact]
    public void ThrowingMemoryGetterDoesNotTransferOwnership()
    {
        using var owner = new TrackedOwner(new byte[4]) { ThrowOnMemory = true };
        Assert.Throws<InvalidOperationException>(() =>
            new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(1, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    /// <summary>
    ///     Checks the raster becomes inaccessible before a reentrant release callback and repeated disposal never
    ///     releases the owner twice.
    /// </summary>
    [Fact]
    public void ReentrantDisposerSeesInvalidRasterAndCannotReleaseTwice()
    {
        var owner = new TrackedOwner(new byte[4]);
        var lease = new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight);
        owner.OnDispose = () =>
        {
            Assert.Throws<ObjectDisposedException>(() => lease.Raster);
            lease.Dispose();
        };
        lease.Dispose();
        lease.Dispose();
        Assert.Equal(1, owner.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => lease.Raster);
    }

    /// <summary>
    ///     Holds the original release callback open while a second disposal verifies raster invalidation and exactly one
    ///     owner-release attempt.
    /// </summary>
    /// <returns>Completion after the test releases the barrier and the original disposal returns.</returns>
    [Fact]
    public async Task ConcurrentDisposalAttemptsReleaseOnceWhileTheOwnerIsStillReturning()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var owner = new TrackedOwner(new byte[4]);
        var lease = new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight);
        owner.OnDispose = () =>
        {
            entered.Set();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        };
        var first = Task.Run(lease.Dispose, TestContext.Current.CancellationToken);
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            lease.Dispose();
            Assert.Equal(1, owner.DisposeCount);
            Assert.False(first.IsCompleted);
            Assert.Throws<ObjectDisposedException>(() => lease.Raster);
        }
        finally
        {
            release.Set();
        }

        await first;
        Assert.Equal(1, owner.DisposeCount);
    }

    /// <summary>
    ///     Checks a throwing owner release remains observable on the first disposal and is not retried by later disposal
    ///     calls.
    /// </summary>
    [Fact]
    public void AThrowingReleaseIsObservableAndNeverRetriedImplicitly()
    {
        var owner = new TrackedOwner(new byte[4])
            { OnDispose = () => throw new InvalidOperationException("release failed") };
        var lease = new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight);
        Assert.Throws<InvalidOperationException>(lease.Dispose);
        lease.Dispose();
        Assert.Equal(1, owner.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => lease.Raster);
    }

    /// <summary>
    ///     Wraps caller-supplied storage with observable memory reads, release attempts and an optional reentrant release
    ///     callback.
    /// </summary>
    /// <param name="memory">The test storage exposed before release.</param>
    private sealed class TrackedOwner(Memory<byte> memory) : IMemoryOwner<byte>
    {
        private int _disposed;

        /// <summary>Reads the release-attempt count with volatile visibility for the concurrent disposal test.</summary>
        internal int DisposeCount => Volatile.Read(ref _disposed);

        internal int MemoryReads { get; private set; }
        internal bool ThrowOnMemory { get; init; }
        internal Action? OnDispose { get; set; }

        /// <summary>Counts each memory access, optionally injects a getter failure and rejects access after any release attempt.</summary>
        public Memory<byte> Memory
        {
            get
            {
                MemoryReads++;
                if (ThrowOnMemory)
                {
                    throw new InvalidOperationException("memory failed");
                }

                ObjectDisposedException.ThrowIf(DisposeCount != 0, this);
                return memory;
            }
        }

        /// <summary>Atomically counts a release attempt before invoking the configured failure or reentrancy callback.</summary>
        public void Dispose()
        {
            Interlocked.Increment(ref _disposed);
            OnDispose?.Invoke();
        }
    }

    /// <summary>Exposes managed test pixels through a custom memory manager rather than array-backed Memory.</summary>
    /// <param name="pixels">The storage retained by this fixture.</param>
    private sealed class NonArrayMemory(byte[] pixels) : MemoryManager<byte>
    {
        /// <summary>Returns the fixture pixel span without allocating or copying the payload.</summary>
        /// <returns>The original managed pixel storage.</returns>
        public override Span<byte> GetSpan()
        {
            return pixels;
        }

        /// <summary>Rejects pinning because these borrowed-memory tests require only span access.</summary>
        /// <param name="elementIndex">The unused requested pin offset.</param>
        /// <returns>No handle; pinning always throws.</returns>
        /// <exception cref="NotSupportedException">This fixture does not support pinning.</exception>
        public override MemoryHandle Pin(int elementIndex = 0)
        {
            throw new NotSupportedException();
        }

        /// <summary>Performs no work because the fixture never creates a pin.</summary>
        public override void Unpin()
        {
        }

        /// <summary>Leaves the caller-supplied managed pixel array intact when the memory-manager facade is disposed.</summary>
        /// <param name="disposing">The disposal mode, which does not change this fixture behavior.</param>
        protected override void Dispose(bool disposing)
        {
        }
    }
}
