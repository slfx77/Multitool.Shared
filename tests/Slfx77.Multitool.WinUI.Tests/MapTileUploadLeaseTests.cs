// SPDX-License-Identifier: 0BSD
using System.Buffers;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Maps;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Exercises the production upload lifetime and exact-length adapter without native graphics.</summary>
public sealed class MapTileUploadLeaseTests
{
    private static MapRectangle Bounds => new(0, 0, 2, 1);

    [Theory]
    [InlineData(MapRasterAlpha.Opaque)]
    [InlineData(MapRasterAlpha.Premultiplied)]
    public void BorrowedExactArrayIsNeverCopiedOrOwned(MapRasterAlpha alpha)
    {
        byte[] pixels = [7, 21, 32, 255, 51, 61, 71, 255];
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using (var upload = MapTileUploadLease.Prepare(Raster(pixels, alpha), null, pool, buffers.Scratch, TestContext.Current.CancellationToken))
        {
            Assert.Same(pixels, upload.Pixels);
            Assert.True(upload.RedFirst);
            Assert.False(upload.Converted);
            Assert.Equal(0, pool.Diagnostics.AllocatedBytes);
        }
        Assert.Equal((byte)7, pixels[0]);
    }

    [Fact]
    public void OwnedExactArrayStaysLiveUntilUploadFinishesAndThenReturnsExactlyOnce()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = buffers.Source.Rent(8);
        owner.Memory.Span.Fill(31);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal(1, pool.Diagnostics.LiveArrays);
        Assert.Equal(0, pool.Diagnostics.IdleArrays);
        Assert.All(upload.Pixels!, b => Assert.Equal((byte)31, b));
        upload.Dispose(); upload.Dispose();
        Assert.Throws<ObjectDisposedException>(() => upload.Pixels);
        Assert.Throws<ObjectDisposedException>(() => source.Raster);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(1, pool.Diagnostics.IdleArrays);
    }

    [Fact]
    public void OverRentedSourceCopiesOnlyLogicalPrefixAndReleasesBeforeUpload()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner([1, 2, 3, 255, 4, 5, 6, 255, 99, 100, 101]);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Premultiplied);
        using var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([1, 2, 3, 255, 4, 5, 6, 255], upload.Pixels!);
        Assert.Equal(8, upload.Pixels!.Length);
        Assert.Equal(1, owner.Releases);
        Assert.Equal(8, pool.Diagnostics.AllocatedBytes);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
    }

    [Fact]
    public void BorrowedOffsetSliceTakesOneCountedExactCopy()
    {
        byte[] pixels = [99, 1, 2, 3, 255, 4, 5, 6, 255, 98];
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using var upload = MapTileUploadLease.Prepare(Raster(pixels.AsMemory(1, 8), MapRasterAlpha.Opaque), null, pool, buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([1, 2, 3, 255, 4, 5, 6, 255], upload.Pixels!);
        Assert.Equal(1, pool.Diagnostics.AllocatedArrays);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
    }

    [Fact]
    public void DirtyScratchConversionZerosHiddenRgbAndPreservesSource()
    {
        byte[] pixels = [250, 17, 93, 0, 90, 180, 240, 85];
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using (var dirty = buffers.Scratch.Rent(8)) dirty.Memory.Span.Fill(199);
        using var upload = MapTileUploadLease.Prepare(Raster(pixels, MapRasterAlpha.Straight), null, pool, buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([0, 0, 0, 0, 80, 60, 30, 85], upload.Pixels!);
        Assert.Equal<byte>([250, 17, 93, 0, 90, 180, 240, 85], pixels);
        Assert.False(upload.RedFirst);
        Assert.True(upload.Converted);
        Assert.Equal(1, pool.Diagnostics.Reuses);
    }

    [Fact]
    public void PreCanceledPreparationConsumesOwnedSourceWithoutRentingScratch()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[8]);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Straight);
        Assert.Throws<OperationCanceledException>(() => MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, new CancellationToken(true)));
        Assert.Equal(1, owner.Releases);
        Assert.Equal(0, pool.Diagnostics.ScratchRents);
    }

    [Fact]
    public void OldScratchEpochRejectsCopyAndStillReleasesExternalSource()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[9]);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        pool.Reset(true, 100, 4);
        Assert.Throws<ObjectDisposedException>(() => MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, TestContext.Current.CancellationToken));
        Assert.Equal(1, owner.Releases);
        Assert.Equal(0, pool.Diagnostics.LiveBytes);
        Assert.Equal(0, pool.Diagnostics.AllocatedBytes);
    }

    [Fact]
    public void ThrowingExternalReleaseStaysVisibleAfterAllQueuesAndRentalsEmpty()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[8], () => throw new InvalidOperationException("release"));
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, TestContext.Current.CancellationToken);
        upload.Dispose(); upload.Dispose();
        Assert.Equal(1, owner.Releases);
        pool.Reset(false, 100, 4);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(1, pool.Diagnostics.ReleaseFailures);
    }

    [Fact]
    public void ReentrantExternalReleaseCanRetirePoolWithoutDeadlockOrLivePixelReuse()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[9], () => pool.Reset(false, 100, 4));
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal(1, pool.Diagnostics.LiveArrays); // Prepared scratch remains valid across retirement.
        Assert.Equal(8, upload.Pixels!.Length);
        upload.Dispose();
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(0, pool.Diagnostics.IdleArrays);
    }

    [Fact]
    public void NonArrayPremultipliedOwnerCopiesLiteralPixelsIntoOneCountedRental()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using var manager = new ControlledMemory([3, 5, 7, 255, 11, 13, 17, 255]);
        var owner = new MemoryOwner(manager.Memory);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Premultiplied);
        using var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([3, 5, 7, 255, 11, 13, 17, 255], upload.Pixels!);
        Assert.Equal(1, owner.Releases);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
        Assert.Equal(8, pool.Diagnostics.LiveBytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceReadFaultOrCancellationAfterScratchRentReleasesBothOwners(bool cancel)
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var manager = new ControlledMemory([3, 5, 7, 255, 11, 13, 17, 255]);
        var owner = new MemoryOwner(manager.Memory);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        manager.OnRead = () =>
        {
            Assert.Equal(1, pool.Diagnostics.ScratchRents);
            if (cancel) cancellation.Cancel(); else throw new InvalidDataException("borrowed span fault");
        };
        if (cancel)
            Assert.Throws<OperationCanceledException>(() => MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, cancellation.Token));
        else
            Assert.Throws<InvalidDataException>(() => MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, cancellation.Token));
        Assert.Equal(1, owner.Releases);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(1, pool.Diagnostics.IdleArrays);
    }

    private static MapRaster Raster(ReadOnlyMemory<byte> pixels, MapRasterAlpha alpha) =>
        new(new DecodedImage(2, 1, pixels), Bounds) { Alpha = alpha };

    private sealed class ExternalOwner(byte[] pixels, Action? release = null) : IMemoryOwner<byte>
    {
        public int Releases { get; private set; }
        public Memory<byte> Memory => Releases == 0 ? pixels : throw new ObjectDisposedException(nameof(ExternalOwner));
        public void Dispose() { Releases++; release?.Invoke(); }
    }

    private sealed class MemoryOwner(Memory<byte> memory) : IMemoryOwner<byte>
    {
        public int Releases { get; private set; }
        public Memory<byte> Memory => memory;
        public void Dispose() => Releases++;
    }

    private sealed class ControlledMemory(byte[] bytes) : MemoryManager<byte>
    {
        internal Action? OnRead { get; set; }
        public override Span<byte> GetSpan() { OnRead?.Invoke(); return bytes; }
        public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();
        public override void Unpin() { }
        protected override void Dispose(bool disposing) { }
    }
}
