// SPDX-License-Identifier: 0BSD

using System.Buffers;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Owns a tile's pixel memory until its receiving consumer releases it exactly once.</summary>
/// <remarks>
///     Successful construction transfers the owner; every constructor failure leaves it with the caller. Copying this
///     lease reference does not create another ownership share. A previously obtained raster is borrowed only until
///     disposal, so reading pixels and disposing the lease must be coordinated by the consumer. Concurrent Dispose calls
///     attempt the owner's release once; a throwing external owner is not silently retried or treated as successful.
/// </remarks>
public sealed class MapRasterTileLease : IDisposable
{
    private IMemoryOwner<byte>? _owner;
    private MapRaster? _raster;

    /// <summary>Validates a complete bounded tile before taking ownership of its exact logical pixel prefix.</summary>
    /// <param name="owner">Fully initialized pixel storage, possibly larger than the logical image.</param>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <param name="bounds">Finite positive placement in map coordinates.</param>
    /// <param name="alpha">The existing raster alpha interpretation; bytes are not transformed.</param>
    /// <exception cref="ArgumentNullException">The owner is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Dimensions, placement, alpha or map byte admission are invalid.</exception>
    /// <exception cref="ArgumentException">The owner's memory is shorter than the logical image.</exception>
    /// <exception cref="OverflowException">The logical byte-count multiplication overflows.</exception>
    public MapRasterTileLease(IMemoryOwner<byte> owner, int width, int height, MapRectangle bounds,
        MapRasterAlpha alpha)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var length = checked((long)width * height * 4);
        if (length > MapLimits.MaximumRasterBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        MapValidation.Rectangle(bounds, nameof(bounds));
        if (!Enum.IsDefined(alpha))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha));
        }

        var memory = owner.Memory;
        if (memory.Length < length)
        {
            throw new ArgumentException("Pixel storage is shorter than the tile.", nameof(owner));
        }

        _raster = new MapRaster(new DecodedImage(width, height, memory[..checked((int)length)]), bounds)
            { Alpha = alpha };
        _owner = owner;
    }

    /// <summary>Gets the exact logical image and placement, borrowed only until this lease is disposed.</summary>
    /// <exception cref="ObjectDisposedException">Disposal has invalidated the lease.</exception>
    public MapRaster Raster =>
        Volatile.Read(ref _raster) ?? throw new ObjectDisposedException(nameof(MapRasterTileLease));

    /// <summary>Invalidates future raster access and attempts the transferred owner's release exactly once.</summary>
    public void Dispose()
    {
        Interlocked.Exchange(ref _raster, null);
        Interlocked.Exchange(ref _owner, null)?.Dispose();
    }
}
