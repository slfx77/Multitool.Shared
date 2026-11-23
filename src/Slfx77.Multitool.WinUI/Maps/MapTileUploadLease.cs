// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Prepared exact-length upload bytes and their optional managed lifetime.</summary>
internal sealed class MapTileUploadLease : IDisposable
{
    private readonly MapTileBufferPool _pool;
    private int _disposed;
    private IDisposable? _owner;
    private byte[]? _pixels;

    /// <summary>Retains prepared upload bytes and takes responsibility for releasing their optional owner.</summary>
    /// <param name="pool">The borrowed pool used for owner release and release-failure accounting.</param>
    /// <param name="pixels">The exact upload array, or null for an empty arrival; the array is retained without copying.</param>
    /// <param name="width">The image width, or zero for an empty arrival.</param>
    /// <param name="height">The image height, or zero for an empty arrival.</param>
    /// <param name="redFirst">True for premultiplied RGBA bytes; false for premultiplied BGRA bytes.</param>
    /// <param name="converted">Whether preparation converted straight-alpha pixels.</param>
    /// <param name="owner">The transferred source or scratch owner to release once on disposal, or null for borrowed bytes.</param>
    private MapTileUploadLease(MapTileBufferPool pool, byte[]? pixels, int width, int height,
        bool redFirst, bool converted, IDisposable? owner)
    {
        _pool = pool;
        _pixels = pixels;
        Width = width;
        Height = height;
        RedFirst = redFirst;
        Converted = converted;
        Bytes = pixels?.LongLength ?? 0;
        _owner = owner;
    }

    /// <summary>Gets exact logical bytes; never pass a larger backing array to the native byte[] overload.</summary>
    internal byte[]? Pixels
    {
        get
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            return _pixels;
        }
    }

    /// <summary>Gets width in pixels.</summary>
    internal int Width { get; }

    /// <summary>Gets height in pixels.</summary>
    internal int Height { get; }

    /// <summary>Gets whether bytes are RGBA, otherwise BGRA; both are premultiplied.</summary>
    internal bool RedFirst { get; }

    /// <summary>Gets whether the worker converted straight alpha.</summary>
    internal bool Converted { get; }

    /// <summary>Gets logical upload bytes, also available after release for accounting.</summary>
    internal long Bytes { get; }

    /// <summary>Returns managed bytes only after upload or terminal drop, exactly once.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _pixels = null;
        _pool.Release(Interlocked.Exchange(ref _owner, null));
    }

    /// <summary>Creates an ownerless empty arrival.</summary>
    internal static MapTileUploadLease Empty(MapTileBufferPool pool)
    {
        return new MapTileUploadLease(pool, null, 0, 0, false, false, null);
    }

    /// <summary>Consumes the optional source lease on every path, including failure and cancellation.</summary>
    /// <remarks>Classifies directly; MapRasterUploadPlan's non-whole-memory ToArray route must not run here.</remarks>
    internal static MapTileUploadLease Prepare(MapRaster raster, MapRasterTileLease? source,
        MapTileBufferPool pool, MemoryPool<byte> allocator, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pool);
        IMemoryOwner<byte>? scratch = null;
        try
        {
            ArgumentNullException.ThrowIfNull(raster);
            ArgumentNullException.ThrowIfNull(allocator);
            cancellationToken.ThrowIfCancellationRequested();
            var image = raster.Image;
            var pixels = image.Pixels;
            pool.RecordSource(pixels, source is not null);
            var convert = raster.Alpha == MapRasterAlpha.Straight;
            if (!convert && MemoryMarshal.TryGetArray(pixels, out var direct) && direct.Array is { } array &&
                direct.Offset == 0 && direct.Count == array.Length)
            {
                var result = new MapTileUploadLease(pool, array, image.Width, image.Height, true, false, source);
                source = null;
                return result;
            }

            scratch = allocator.Rent(pixels.Length);
            if (convert)
            {
                PixelBuffers.PremultiplyRgba(pixels.Span, scratch.Memory.Span, cancellationToken);
            }
            else
            {
                // Keep copy cancellation bounded even for externally owned non-array memory.
                for (var offset = 0; offset < pixels.Length; offset += 65536)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = Math.Min(65536, pixels.Length - offset);
                    pixels.Span.Slice(offset, count).CopyTo(scratch.Memory.Span.Slice(offset, count));
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)scratch.Memory, out var prepared) ||
                prepared.Array is not { } exact || prepared.Offset != 0 || exact.Length != pixels.Length)
            {
                throw new InvalidOperationException("The tile pool must return an exact-length array.");
            }

            var uploaded = new MapTileUploadLease(pool, exact, image.Width, image.Height, !convert, convert, scratch);
            scratch = null;
            return uploaded;
        }
        finally
        {
            pool.Release(source);
            pool.Release(scratch);
        }
    }
}
