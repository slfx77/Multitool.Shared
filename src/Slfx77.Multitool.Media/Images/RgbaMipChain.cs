using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Generates bounded RGBA8 mip levels with area-weighted filtering and explicit color interpretation.</summary>
/// <remarks>
///     RGB color uses the sRGB transfer function when requested; alpha and data channels are averaged linearly.
///     Filtering retains straight-alpha channels independently and does not renormalize normal-map vectors.
///     Odd-sized source edges contribute their complete area. Work is linear in the source pixel count;
///     retained allocation is the additional mip payload plus a bounded level list and color lookup table.
/// </remarks>
public static class RgbaMipChain
{
    /// <summary>Counts the complete RGBA8 payload below the borrowed base image without allocating pixels.</summary>
    /// <param name="width">The positive base width.</param>
    /// <param name="height">The positive base height.</param>
    /// <returns>The checked byte count for floor-halved dimensions down to 1 by 1, excluding the base level.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="OverflowException">The complete additional payload cannot be represented by a signed 64-bit count.</exception>
    public static long GetAdditionalByteCount(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        long result = 0;
        while (width > 1 || height > 1)
        {
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
            result = checked(result + (long)width * height * 4);
        }

        return result;
    }

    /// <summary>Builds a complete chain after admitting its entire additional pixel payload.</summary>
    /// <param name="source">The borrowed base image; its pixels must remain stable until this call completes.</param>
    /// <param name="srgb">Whether RGB is decoded to linear light before averaging and encoded back to sRGB afterward.</param>
    /// <param name="maximumAdditionalBytes">The inclusive nonnegative budget for all newly generated RGBA8 levels.</param>
    /// <param name="cancellationToken">
    ///     Cancellation observed before allocation, on every output row and at bounded pixel
    ///     intervals.
    /// </param>
    /// <returns>A read-only level list containing the same source at index zero and independently owned generated images.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is negative.</exception>
    /// <exception cref="ArgumentException">The source does not contain exactly its declared RGBA8 pixel payload.</exception>
    /// <exception cref="InvalidOperationException">The full additional chain exceeds the budget; no source pixels are read.</exception>
    /// <exception cref="OperationCanceledException">Generation is canceled; no partial chain is returned.</exception>
    /// <exception cref="OverflowException">A dimension or payload calculation cannot be represented.</exception>
    public static IReadOnlyList<DecodedImage> Create(DecodedImage source, bool srgb, long maximumAdditionalBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumAdditionalBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (checked((long)source.Width * source.Height * 4) != source.Pixels.Length)
        {
            throw new ArgumentException("The RGBA buffer does not match the image dimensions.", nameof(source));
        }

        var additionalBytes = GetAdditionalByteCount(source.Width, source.Height);
        if (additionalBytes > maximumAdditionalBytes)
        {
            throw new InvalidOperationException("The complete RGBA mip chain exceeds the additional pixel budget.");
        }

        var levels = new List<DecodedImage> { source };
        var colorLookup = srgb && additionalBytes != 0 ? CreateColorLookup() : null;
        var previous = source;
        while (previous.Width > 1 || previous.Height > 1)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var width = Math.Max(1, previous.Width / 2);
            var height = Math.Max(1, previous.Height / 2);
            var pixels = new byte[checked(width * height * 4)];
            Filter(previous, width, height, pixels, colorLookup, cancellationToken);
            previous = new DecodedImage(width, height, pixels);
            levels.Add(previous);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return levels.AsReadOnly();
    }

    /// <summary>Integrates each destination footprint using exact integer overlap boundaries, including odd source edges.</summary>
    /// <param name="source">The preceding complete level.</param>
    /// <param name="width">The floor-halved destination width.</param>
    /// <param name="height">The floor-halved destination height.</param>
    /// <param name="destination">The exact owned RGBA8 destination buffer.</param>
    /// <param name="colorLookup">An sRGB-to-linear table, or null for linear data channels.</param>
    /// <param name="cancellationToken">Cancellation checked for every row and each group of at most 128 destination pixels.</param>
    private static void Filter(DecodedImage source, int width, int height, Span<byte> destination,
        double[]? colorLookup, CancellationToken cancellationToken)
    {
        var pixels = source.Pixels.Span;
        var area = (double)source.Width * source.Height;
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var top = (long)y * source.Height;
            var bottom = (long)(y + 1) * source.Height;
            var firstY = (int)(top / height);
            var lastY = (int)((bottom + height - 1) / height);
            for (var x = 0; x < width; x++)
            {
                if ((x & 127) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var left = (long)x * source.Width;
                var right = (long)(x + 1) * source.Width;
                var firstX = (int)(left / width);
                var lastX = (int)((right + width - 1) / width);
                double red = 0, green = 0, blue = 0, alpha = 0;
                for (var sy = firstY; sy < lastY; sy++)
                {
                    var vertical = Math.Min(bottom, (long)(sy + 1) * height) - Math.Max(top, (long)sy * height);
                    for (var sx = firstX; sx < lastX; sx++)
                    {
                        var horizontal = Math.Min(right, (long)(sx + 1) * width) - Math.Max(left, (long)sx * width);
                        var weight = (double)horizontal * vertical;
                        var offset = (sy * source.Width + sx) * 4;
                        red += Decode(pixels[offset], colorLookup) * weight;
                        green += Decode(pixels[offset + 1], colorLookup) * weight;
                        blue += Decode(pixels[offset + 2], colorLookup) * weight;
                        alpha += pixels[offset + 3] / 255.0 * weight;
                    }
                }

                var target = (y * width + x) * 4;
                destination[target] = Encode(red / area, colorLookup is not null);
                destination[target + 1] = Encode(green / area, colorLookup is not null);
                destination[target + 2] = Encode(blue / area, colorLookup is not null);
                destination[target + 3] = Encode(alpha / area, false);
            }
        }
    }

    /// <summary>Creates the fixed lookup for decoding the 256 possible sRGB channel values.</summary>
    /// <returns>Linear-light values without changing the independently filtered alpha channel.</returns>
    private static double[] CreateColorLookup()
    {
        var values = new double[256];
        for (var index = 0; index < values.Length; index++)
        {
            var encoded = index / 255.0;
            values[index] = encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4);
        }

        return values;
    }

    /// <summary>Interprets one stored channel as linear data or decoded sRGB color.</summary>
    /// <param name="value">The encoded source byte.</param>
    /// <param name="colorLookup">Optional sRGB decoding values.</param>
    /// <returns>A normalized linear channel.</returns>
    private static double Decode(byte value, double[]? colorLookup)
    {
        return colorLookup is null ? value / 255.0 : colorLookup[value];
    }

    /// <summary>Encodes a filtered linear channel, rounds to the nearest byte and clamps floating-point boundary error.</summary>
    /// <param name="value">The finite normalized weighted average.</param>
    /// <param name="srgb">Whether this RGB channel requires sRGB encoding.</param>
    /// <returns>The nearest nonnegative byte; exact half-byte values round upward.</returns>
    private static byte Encode(double value, bool srgb)
    {
        if (srgb)
        {
            value = value <= 0.0031308 ? value * 12.92 : 1.055 * Math.Pow(value, 1 / 2.4) - 0.055;
        }

        return (byte)Math.Clamp((int)Math.Floor(value * 255 + 0.5), 0, 255);
    }
}
