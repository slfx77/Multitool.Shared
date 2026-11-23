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
    /// <summary>Supplies the common placement for the two-pixel upload fixtures.</summary>
    private static MapRectangle Bounds => new(0, 0, 2, 1);

    /// <summary>
    ///     Checks an exact opaque or premultiplied source array is uploaded by identity with no pool allocation and
    ///     remains unchanged after disposal.
    /// </summary>
    /// <param name="alpha">The alpha mode that requires no pixel conversion.</param>
    [Theory]
    [InlineData(MapRasterAlpha.Opaque)]
    [InlineData(MapRasterAlpha.Premultiplied)]
    public void BorrowedExactArrayIsNeverCopiedOrOwned(MapRasterAlpha alpha)
    {
        byte[] pixels = [7, 21, 32, 255, 51, 61, 71, 255];
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using (var upload = MapTileUploadLease.Prepare(Raster(pixels, alpha), null, pool, buffers.Scratch,
                   TestContext.Current.CancellationToken))
        {
            Assert.Same(pixels, upload.Pixels);
            Assert.True(upload.RedFirst);
            Assert.False(upload.Converted);
            Assert.Equal(0, pool.Diagnostics.AllocatedBytes);
        }

        Assert.Equal((byte)7, pixels[0]);
    }

    /// <summary>
    ///     Checks an owned exact array stays live through upload and is returned once when upload disposal invalidates
    ///     both views.
    /// </summary>
    [Fact]
    public void OwnedExactArrayStaysLiveUntilUploadFinishesAndThenReturnsExactlyOnce()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = buffers.Source.Rent(8);
        owner.Memory.Span.Fill(31);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch,
            TestContext.Current.CancellationToken);
        Assert.Equal(1, pool.Diagnostics.LiveArrays);
        Assert.Equal(0, pool.Diagnostics.IdleArrays);
        Assert.All(upload.Pixels!, b => Assert.Equal((byte)31, b));
        upload.Dispose();
        upload.Dispose();
        Assert.Throws<ObjectDisposedException>(() => upload.Pixels);
        Assert.Throws<ObjectDisposedException>(() => source.Raster);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(1, pool.Diagnostics.IdleArrays);
    }

    /// <summary>
    ///     Checks oversized source storage copies only eight logical bytes into one exact scratch rental and releases the
    ///     source before upload disposal.
    /// </summary>
    [Fact]
    public void OverRentedSourceCopiesOnlyLogicalPrefixAndReleasesBeforeUpload()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner([1, 2, 3, 255, 4, 5, 6, 255, 99, 100, 101]);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Premultiplied);
        using var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([1, 2, 3, 255, 4, 5, 6, 255], upload.Pixels!);
        Assert.Equal(8, upload.Pixels!.Length);
        Assert.Equal(1, owner.Releases);
        Assert.Equal(8, pool.Diagnostics.AllocatedBytes);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
    }

    /// <summary>
    ///     Checks an offset borrowed slice receives one exact-length copy without including its surrounding sentinel
    ///     bytes.
    /// </summary>
    [Fact]
    public void BorrowedOffsetSliceTakesOneCountedExactCopy()
    {
        byte[] pixels = [99, 1, 2, 3, 255, 4, 5, 6, 255, 98];
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using var upload = MapTileUploadLease.Prepare(Raster(pixels.AsMemory(1, 8), MapRasterAlpha.Opaque), null, pool,
            buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([1, 2, 3, 255, 4, 5, 6, 255], upload.Pixels!);
        Assert.Equal(1, pool.Diagnostics.AllocatedArrays);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
    }

    /// <summary>
    ///     Checks reused dirty scratch receives literal premultiplied BGRA values, including zero hidden color, while the
    ///     straight-alpha source is unchanged.
    /// </summary>
    [Fact]
    public void DirtyScratchConversionZerosHiddenRgbAndPreservesSource()
    {
        byte[] pixels = [250, 17, 93, 0, 90, 180, 240, 85];
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using (var dirty = buffers.Scratch.Rent(8))
        {
            dirty.Memory.Span.Fill(199);
        }

        using var upload = MapTileUploadLease.Prepare(Raster(pixels, MapRasterAlpha.Straight), null, pool,
            buffers.Scratch, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([0, 0, 0, 0, 80, 60, 30, 85], upload.Pixels!);
        Assert.Equal<byte>([250, 17, 93, 0, 90, 180, 240, 85], pixels);
        Assert.False(upload.RedFirst);
        Assert.True(upload.Converted);
        Assert.Equal(1, pool.Diagnostics.Reuses);
    }

    /// <summary>
    ///     Checks preparation with an already canceled token releases its owned source without renting conversion
    ///     scratch.
    /// </summary>
    [Fact]
    public void PreCanceledPreparationConsumesOwnedSourceWithoutRentingScratch()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[8]);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Straight);
        Assert.Throws<OperationCanceledException>(() =>
            MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, new CancellationToken(true)));
        Assert.Equal(1, owner.Releases);
        Assert.Equal(0, pool.Diagnostics.ScratchRents);
    }

    /// <summary>
    ///     Checks a stale scratch capability refuses a required copy after pool reset while still releasing the external
    ///     source.
    /// </summary>
    [Fact]
    public void OldScratchEpochRejectsCopyAndStillReleasesExternalSource()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[9]);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        pool.Reset(true, 100, 4);
        Assert.Throws<ObjectDisposedException>(() =>
            MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch,
                TestContext.Current.CancellationToken));
        Assert.Equal(1, owner.Releases);
        Assert.Equal(0, pool.Diagnostics.LiveBytes);
        Assert.Equal(0, pool.Diagnostics.AllocatedBytes);
    }

    /// <summary>
    ///     Checks a throwing external release is attempted once and remains counted after pool reset leaves no live
    ///     arrays.
    /// </summary>
    [Fact]
    public void ThrowingExternalReleaseStaysVisibleAfterAllQueuesAndRentalsEmpty()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[8], () => throw new InvalidOperationException("release"));
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch,
            TestContext.Current.CancellationToken);
        upload.Dispose();
        upload.Dispose();
        Assert.Equal(1, owner.Releases);
        pool.Reset(false, 100, 4);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(1, pool.Diagnostics.ReleaseFailures);
    }

    /// <summary>Checks source-release reentrancy can retire the pool while prepared scratch stays valid until upload disposal.</summary>
    [Fact]
    public void ReentrantExternalReleaseCanRetirePoolWithoutDeadlockOrLivePixelReuse()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        var owner = new ExternalOwner(new byte[9], () => pool.Reset(false, 100, 4));
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Opaque);
        var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch,
            TestContext.Current.CancellationToken);
        Assert.Equal(1, pool.Diagnostics.LiveArrays); // Prepared scratch remains valid across retirement.
        Assert.Equal(8, upload.Pixels!.Length);
        upload.Dispose();
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(0, pool.Diagnostics.IdleArrays);
    }

    /// <summary>
    ///     Checks non-array premultiplied memory copies its literal pixels into one counted rental and releases the
    ///     source owner.
    /// </summary>
    [Fact]
    public void NonArrayPremultipliedOwnerCopiesLiteralPixelsIntoOneCountedRental()
    {
        using var pool = new MapTileBufferPool(100, 4);
        using var buffers = pool.OpenRequest();
        using var manager = new ControlledMemory([3, 5, 7, 255, 11, 13, 17, 255]);
        var owner = new MemoryOwner(manager.Memory);
        var source = new MapRasterTileLease(owner, 2, 1, Bounds, MapRasterAlpha.Premultiplied);
        using var upload = MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([3, 5, 7, 255, 11, 13, 17, 255], upload.Pixels!);
        Assert.Equal(1, owner.Releases);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
        Assert.Equal(8, pool.Diagnostics.LiveBytes);
    }

    /// <summary>
    ///     Injects a source-span fault or cancellation after scratch admission and checks both source and scratch owners
    ///     retire.
    /// </summary>
    /// <param name="cancel">Whether the span callback cancels the request instead of throwing an input-data error.</param>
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
            if (cancel)
            {
                cancellation.Cancel();
            }
            else
            {
                throw new InvalidDataException("borrowed span fault");
            }
        };
        if (cancel)
        {
            Assert.Throws<OperationCanceledException>(() =>
                MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, cancellation.Token));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() =>
                MapTileUploadLease.Prepare(source.Raster, source, pool, buffers.Scratch, cancellation.Token));
        }

        Assert.Equal(1, owner.Releases);
        Assert.Equal(1, pool.Diagnostics.ScratchRents);
        Assert.Equal(0, pool.Diagnostics.LiveArrays);
        Assert.Equal(1, pool.Diagnostics.IdleArrays);
    }

    /// <summary>Builds the two-pixel raster around borrowed storage without changing its requested alpha declaration.</summary>
    /// <param name="pixels">Exactly the logical image bytes exposed by the test.</param>
    /// <param name="alpha">The declared source alpha interpretation.</param>
    /// <returns>The raster with the shared test placement.</returns>
    private static MapRaster Raster(ReadOnlyMemory<byte> pixels, MapRasterAlpha alpha)
    {
        return new MapRaster(new DecodedImage(2, 1, pixels), Bounds) { Alpha = alpha };
    }

    /// <summary>Tracks release attempts around an external pixel array and optionally injects a release callback.</summary>
    /// <param name="pixels">The externally supplied array.</param>
    /// <param name="release">The optional callback invoked after counting each release attempt.</param>
    private sealed class ExternalOwner(byte[] pixels, Action? release = null) : IMemoryOwner<byte>
    {
        public int Releases { get; private set; }

        /// <summary>Exposes the external array only until the first release attempt.</summary>
        public Memory<byte> Memory => Releases == 0 ? pixels : throw new ObjectDisposedException(nameof(ExternalOwner));

        /// <summary>
        ///     Counts a release attempt before invoking the optional callback, allowing tests to observe retries or
        ///     reentrancy.
        /// </summary>
        public void Dispose()
        {
            Releases++;
            release?.Invoke();
        }
    }

    /// <summary>Wraps arbitrary borrowed memory with a release counter without owning its memory manager.</summary>
    /// <param name="memory">The borrowed storage returned unchanged by the fixture.</param>
    private sealed class MemoryOwner(Memory<byte> memory) : IMemoryOwner<byte>
    {
        public int Releases { get; private set; }

        /// <summary>Returns the supplied memory unchanged; this fixture does not invalidate it on release.</summary>
        public Memory<byte> Memory => memory;

        /// <summary>Counts each release call without disposing the separately owned memory manager.</summary>
        public void Dispose()
        {
            Releases++;
        }
    }

    /// <summary>Supplies non-array memory whose span access can inject a fault or cancellation at a controlled point.</summary>
    /// <param name="bytes">The managed bytes retained by the fixture.</param>
    private sealed class ControlledMemory(byte[] bytes) : MemoryManager<byte>
    {
        internal Action? OnRead { get; set; }

        /// <summary>Runs the configured read callback before returning the original byte span.</summary>
        /// <returns>The source bytes when the callback completes successfully.</returns>
        public override Span<byte> GetSpan()
        {
            OnRead?.Invoke();
            return bytes;
        }

        /// <summary>Rejects pinning because the upload fixture exercises span reads rather than native pointers.</summary>
        /// <param name="elementIndex">The unused requested pin offset.</param>
        /// <returns>No handle; pinning always throws.</returns>
        /// <exception cref="NotSupportedException">This fixture does not support pinning.</exception>
        public override MemoryHandle Pin(int elementIndex = 0)
        {
            throw new NotSupportedException();
        }

        /// <summary>Performs no work because the controlled memory fixture never creates a pin.</summary>
        public override void Unpin()
        {
        }

        /// <summary>Leaves the managed source bytes intact when the controlled memory facade is disposed.</summary>
        /// <param name="disposing">The disposal mode, which does not change this fixture behavior.</param>
        protected override void Dispose(bool disposing)
        {
        }
    }
}
