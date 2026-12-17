using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes little-endian packed component fields into independently owned straight-alpha RGBA8 pixels.</summary>
/// <remarks>
///     The first four component descriptors specify red, green, blue and alpha. Absent color fields become zero;
///     absent alpha becomes opaque. Integer normalization rounds to the nearest byte without premultiplication
///     or color-space conversion. Row padding is consumed but never interpreted as pixels.
///     Owned AWE adaptation under the root 0BSD license; source provenance is recorded in NOTICE.md.
/// </remarks>
public static class PackedPixelDecoder
{
    private const int ComponentCount = 4;

    /// <summary>Validates one complete packed image and its decoded budget before allocating RGBA output.</summary>
    /// <param name="pixels">Exactly one image including all row padding, borrowed unchanged through the call.</param>
    /// <param name="width">The positive image width in pixels.</param>
    /// <param name="height">The positive image height in rows, stored from top to bottom.</param>
    /// <param name="stride">The positive stored row length, at least width times bytes per pixel.</param>
    /// <param name="bytesPerPixel">The little-endian storage width, from one through eight bytes.</param>
    /// <param name="shifts">At least four least-significant-bit offsets; later entries are ignored.</param>
    /// <param name="bits">At least four contiguous field widths, each zero through 32; later entries are ignored.</param>
    /// <param name="maximumDecodedBytes">The positive inclusive RGBA allocation budget.</param>
    /// <param name="cancellationToken">
    ///     Checked before admission/allocation, on every row, every 1024 pixels and before
    ///     returning.
    /// </param>
    /// <returns>A top-left-origin image backed by a new pixel array independent of the borrowed source.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or the decoded budget is not positive.</exception>
    /// <exception cref="ArgumentException">Fewer than four shifts or field widths are supplied.</exception>
    /// <exception cref="InvalidDataException">
    ///     The layout, stride, payload extent, decoded budget or managed array size is
    ///     invalid.
    /// </exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled; no partial image is returned.</exception>
    public static DecodedImage Decode(ReadOnlySpan<byte> pixels, int width, int height, int stride,
        int bytesPerPixel, ReadOnlySpan<int> shifts, ReadOnlySpan<int> bits,
        long maximumDecodedBytes = 256L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        ValidateLayout(bytesPerPixel, shifts, bits);

        var pixelCount = (long)width * height;
        if (pixelCount > Array.MaxLength / ComponentCount)
        {
            throw new InvalidDataException("The decoded packed image exceeds managed array limits.");
        }

        var decodedLength = checked((int)(pixelCount * ComponentCount));
        if (decodedLength > maximumDecodedBytes)
        {
            throw new InvalidDataException("The decoded packed image exceeds the decoded-pixel budget.");
        }

        var minimumStride = (long)width * bytesPerPixel;
        if (stride < minimumStride)
        {
            throw new InvalidDataException($"The packed row stride {stride} is smaller than {minimumStride}.");
        }

        var encodedLength = (long)stride * height;
        if (pixels.Length != encodedLength)
        {
            throw new InvalidDataException($"The packed image has {pixels.Length} bytes, expected {encodedLength}.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var rgba = new byte[decodedLength];
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceRow = y * stride;
            for (var x = 0; x < width; x++)
            {
                if ((x & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var source = sourceRow + x * bytesPerPixel;
                ulong packed = 0;
                for (var index = 0; index < bytesPerPixel; index++)
                {
                    packed |= (ulong)pixels[source + index] << (index * 8);
                }

                var target = (y * width + x) * ComponentCount;
                for (var component = 0; component < ComponentCount; component++)
                {
                    rgba[target + component] = DecodeComponent(packed, shifts[component], bits[component],
                        component == 3 ? byte.MaxValue : (byte)0);
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, rgba);
    }

    /// <summary>Checks each component independently, preserving overlapping fields and absent fields at the storage boundary.</summary>
    /// <param name="bytesPerPixel">The proposed one-through-eight-byte storage width.</param>
    /// <param name="shifts">Borrowed component offsets; the first four entries are used.</param>
    /// <param name="bits">Borrowed component widths; the first four entries are used.</param>
    /// <exception cref="ArgumentException">A descriptor span is too short.</exception>
    /// <exception cref="InvalidDataException">Storage or a component field is outside the supported range.</exception>
    private static void ValidateLayout(int bytesPerPixel, ReadOnlySpan<int> shifts, ReadOnlySpan<int> bits)
    {
        if (bytesPerPixel is <= 0 or > sizeof(ulong))
        {
            throw new InvalidDataException($"The packed layout has unsupported {bytesPerPixel}-byte pixels.");
        }

        if (shifts.Length < ComponentCount || bits.Length < ComponentCount)
        {
            throw new ArgumentException("A packed pixel layout needs four shifts and four bit widths.");
        }

        var packedBits = bytesPerPixel * 8;
        for (var component = 0; component < ComponentCount; component++)
        {
            if (shifts[component] < 0 || bits[component] < 0 || bits[component] > 32 ||
                shifts[component] > packedBits || bits[component] > packedBits - shifts[component])
            {
                throw new InvalidDataException(
                    $"Packed component {component} occupies invalid bits {shifts[component]}+{bits[component]} of {packedBits}.");
            }
        }
    }

    /// <summary>Normalizes one admitted field to a byte using nearest integer rounding.</summary>
    /// <param name="packed">The little-endian source pixel.</param>
    /// <param name="shift">The admitted field offset, used only for nonempty fields.</param>
    /// <param name="bits">The admitted field width from zero through 32.</param>
    /// <param name="missing">The channel's value when its field has zero width.</param>
    /// <returns>The straight component value without premultiplication.</returns>
    private static byte DecodeComponent(ulong packed, int shift, int bits, byte missing)
    {
        if (bits == 0)
        {
            return missing;
        }

        var maximum = (1UL << bits) - 1;
        var value = (packed >> shift) & maximum;
        return (byte)((value * byte.MaxValue + maximum / 2) / maximum);
    }
}
