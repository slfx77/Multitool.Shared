// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>Exercises transfer, borrowed views, invalid construction and one-time release without a native renderer.</summary>
public sealed class MapRasterTileLeaseTests
{
    private static MapRectangle Bounds => new(-2, 7, 3, 4);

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

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void InvalidDimensionsDoNotReadOrAcquireOwner(int width, int height)
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterTileLease(owner, width, height, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    [Fact]
    public void ByteCountOverflowDoesNotReadOrAcquireOwner()
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<OverflowException>(() => new MapRasterTileLease(owner, int.MaxValue, int.MaxValue, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    [Fact]
    public void OverMapBudgetIsRejectedBeforeMemoryAccessOrLargeAllocation()
    {
        using var owner = new TrackedOwner(new byte[4]);
        var width = checked((int)(MapLimits.MaximumRasterBytes / 4 + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterTileLease(owner, width, 1, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    [Fact]
    public void DefaultRectangleDoesNotReadOrAcquireOwner()
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterTileLease(owner, 1, 1, default, MapRasterAlpha.Straight));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void UnknownAlphaDoesNotReadOrAcquireOwner(int alpha)
    {
        using var owner = new TrackedOwner(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRasterTileLease(owner, 1, 1, Bounds, (MapRasterAlpha)alpha));
        Assert.Equal(0, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    [Fact]
    public void ShortStorageRemainsCallerOwned()
    {
        using var owner = new TrackedOwner(new byte[3]);
        var failure = Assert.Throws<ArgumentException>(() => new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight));
        Assert.Equal("owner", failure.ParamName);
        Assert.Equal(1, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

    [Fact]
    public void NullOwnerIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new MapRasterTileLease(null!, 1, 1, Bounds, MapRasterAlpha.Straight));
    }

    [Fact]
    public void ThrowingMemoryGetterDoesNotTransferOwnership()
    {
        using var owner = new TrackedOwner(new byte[4]) { ThrowOnMemory = true };
        Assert.Throws<InvalidOperationException>(() => new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight));
        Assert.Equal(1, owner.MemoryReads);
        Assert.Equal(0, owner.DisposeCount);
    }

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
        finally { release.Set(); }
        await first;
        Assert.Equal(1, owner.DisposeCount);
    }

    [Fact]
    public void AThrowingReleaseIsObservableAndNeverRetriedImplicitly()
    {
        var owner = new TrackedOwner(new byte[4]) { OnDispose = () => throw new InvalidOperationException("release failed") };
        var lease = new MapRasterTileLease(owner, 1, 1, Bounds, MapRasterAlpha.Straight);
        Assert.Throws<InvalidOperationException>(lease.Dispose);
        lease.Dispose();
        Assert.Equal(1, owner.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => lease.Raster);
    }

    private sealed class TrackedOwner(Memory<byte> memory) : IMemoryOwner<byte>
    {
        private int _disposed;
        internal int DisposeCount => Volatile.Read(ref _disposed);
        internal int MemoryReads { get; private set; }
        internal bool ThrowOnMemory { get; init; }
        internal Action? OnDispose { get; set; }
        public Memory<byte> Memory
        {
            get
            {
                MemoryReads++;
                if (ThrowOnMemory) throw new InvalidOperationException("memory failed");
                ObjectDisposedException.ThrowIf(DisposeCount != 0, this);
                return memory;
            }
        }
        public void Dispose() { Interlocked.Increment(ref _disposed); OnDispose?.Invoke(); }
    }

    private sealed class NonArrayMemory(byte[] pixels) : MemoryManager<byte>
    {
        public override Span<byte> GetSpan() => pixels;
        public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();
        public override void Unpin() { }
        protected override void Dispose(bool disposing) { }
    }
}
