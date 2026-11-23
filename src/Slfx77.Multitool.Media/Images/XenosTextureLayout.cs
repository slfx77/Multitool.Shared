// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Addresses and copies Xbox 360 Xenos two-dimensional tiled elements.</summary>
/// <remarks>
///     Elements are 4x4 blocks for block-compressed surfaces and texels otherwise; callers choose
///     that interpretation. Row pitch is in elements and is rounded up to 32 for addressing.
///     Payload origins, packed mip placement, base bias, allocation wrapping and byte order are
///     caller policies. This class allocates no storage and never swaps bytes. See its companion notice.
/// </remarks>
public static class XenosTextureLayout
{
    /// <summary>Returns the stored element index relative to the tiled payload origin.</summary>
    /// <param name="x">Nonnegative element column, less than the supplied row pitch.</param>
    /// <param name="y">Nonnegative element row.</param>
    /// <param name="rowPitchElements">Physical pitch in elements, rounded up to 32 internally.</param>
    /// <param name="bytesPerElement">Element size: 1, 2, 4, 8 or 16 bytes.</param>
    /// <returns>An element index, not a byte offset; multiply by the element size with checked arithmetic.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate, pitch or element size is invalid.</exception>
    /// <exception cref="OverflowException">The stored index cannot be represented by a signed 32-bit integer.</exception>
    public static int TiledElementIndex(int x, int y, int rowPitchElements, int bytesPerElement)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowPitchElements);
        if (x >= rowPitchElements)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Column must be less than the physical row pitch.");
        }

        var log2ElementBytes = GetLog2ElementBytes(bytesPerElement);
        return TiledElementIndexCore(x, y, ((long)rowPitchElements + 31) / 32, log2ElementBytes);
    }

    /// <summary>Copies a rectangular window of tiled elements into a caller-owned row-major buffer.</summary>
    /// <param name="source">Tiled payload beginning at the caller-selected surface or allocation origin.</param>
    /// <param name="destination">Linear output buffer. Row padding and bytes after the last element are preserved.</param>
    /// <param name="widthElements">Positive logical window width in elements.</param>
    /// <param name="heightElements">Positive logical window height in elements.</param>
    /// <param name="sourceRowPitchElements">Physical pitch in elements, rounded up to 32 internally.</param>
    /// <param name="bytesPerElement">Element size: 1, 2, 4, 8 or 16 bytes.</param>
    /// <param name="destinationRowPitchBytes">Byte stride between output rows, at least the active row size.</param>
    /// <param name="sourceOriginX">Nonnegative source window column in elements.</param>
    /// <param name="sourceOriginY">Nonnegative source window row in elements.</param>
    /// <exception cref="ArgumentOutOfRangeException">Dimensions, pitches, element size or window coordinates are invalid.</exception>
    /// <exception cref="ArgumentException">The buffers overlap or the destination is too short.</exception>
    /// <exception cref="InvalidDataException">A sampled source element extends beyond the payload.</exception>
    /// <exception cref="OverflowException">An extent or address exceeds a signed 32-bit integer.</exception>
    /// <remarks>
    ///     Every sampled source range is checked before any destination byte is written. Cropping never
    ///     compacts tiled storage or infers padding from logical dimensions. Source trailing bytes are allowed.
    ///     The two passes take time proportional to the window area and constant auxiliary space.
    /// </remarks>
    public static void Untile(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        int widthElements,
        int heightElements,
        int sourceRowPitchElements,
        int bytesPerElement,
        int destinationRowPitchBytes,
        int sourceOriginX = 0,
        int sourceOriginY = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthElements);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightElements);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceRowPitchElements);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceOriginX);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceOriginY);
        var log2ElementBytes = GetLog2ElementBytes(bytesPerElement);
        var endX = checked(sourceOriginX + widthElements);
        var endY = checked(sourceOriginY + heightElements);
        if (endX > sourceRowPitchElements)
        {
            throw new ArgumentOutOfRangeException(nameof(widthElements),
                "Source window exceeds its physical row pitch.");
        }

        var activeRowBytes = checked(widthElements * bytesPerElement);
        if (destinationRowPitchBytes < activeRowBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(destinationRowPitchBytes), "Output rows overlap.");
        }

        var requiredBytes = checked((heightElements - 1) * destinationRowPitchBytes + activeRowBytes);
        if (destination.Length < requiredBytes)
        {
            throw new ArgumentException("Destination is shorter than the requested output extent.",
                nameof(destination));
        }

        if (source.Overlaps(destination))
        {
            throw new ArgumentException("Tiled input and linear output must not overlap.", nameof(destination));
        }

        var pitchTiles = ((long)sourceRowPitchElements + 31) / 32;
        for (var y = sourceOriginY; y < endY; y++)
        {
            for (var x = sourceOriginX; x < endX; x++)
            {
                var offset = checked(TiledElementIndexCore(x, y, pitchTiles, log2ElementBytes) * bytesPerElement);
                if (offset > source.Length - bytesPerElement)
                {
                    throw new InvalidDataException($"Tiled source is truncated at element ({x},{y}), byte {offset}.");
                }
            }
        }

        for (var y = 0; y < heightElements; y++)
        {
            var destinationRow = y * destinationRowPitchBytes;
            for (var x = 0; x < widthElements; x++)
            {
                var offset = checked(TiledElementIndexCore(sourceOriginX + x, sourceOriginY + y,
                    pitchTiles, log2ElementBytes) * bytesPerElement);
                source.Slice(offset, bytesPerElement)
                    .CopyTo(destination.Slice(destinationRow + x * bytesPerElement, bytesPerElement));
            }
        }
    }

    /// <summary>Validates the bounded hardware element-size set and returns its address shift.</summary>
    /// <param name="bytesPerElement">Requested bytes per stored element.</param>
    private static int GetLog2ElementBytes(int bytesPerElement)
    {
        return bytesPerElement switch
        {
            1 => 0,
            2 => 1,
            4 => 2,
            8 => 3,
            16 => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(bytesPerElement),
                "Element size must be 1, 2, 4, 8 or 16 bytes.")
        };
    }

    /// <summary>Interleaves validated coordinates with checked intermediates and no payload access.</summary>
    /// <param name="x">Validated nonnegative element column within the supplied pitch.</param>
    /// <param name="y">Validated nonnegative element row.</param>
    /// <param name="pitchTiles">Positive row pitch rounded up to a count of 32-element tiles.</param>
    /// <param name="log2ElementBytes">Validated element-size shift from zero through four.</param>
    private static int TiledElementIndexCore(int x, int y, long pitchTiles, int log2ElementBytes)
    {
        checked
        {
            // Functional bit-interleave rule recovered from the game's XGraphics upload path;
            // no SDK, emulator or decompiled implementation is included in this source.
            var macro = (y / 32 * pitchTiles + x / 32) * (128L << log2ElementBytes);
            var micro = ((x & 7) + (y & 6) * 4L) * (1L << log2ElementBytes);
            var offset = macro + (micro & ~15L) * 2 + (micro & 15)
                         + (y & 8) * (8L << log2ElementBytes) + (y & 1) * 16L;
            var address = (offset & ~511L) * 8 + (offset & 448) * 4 + (offset & 63)
                          + (y & 16) * 128L + (((y & 8) / 4 + x / 8) & 3) * 64L;
            return (int)(address >> log2ElementBytes);
        }
    }
}
