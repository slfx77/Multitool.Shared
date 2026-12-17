namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Converts a captured sRGB BGRA8 target into straight-alpha RGBA8.</summary>
/// <remarks>
///     Blending composes into the target in linear light, so partially covered pixels hold
///     premultiplied linear color encoded as sRGB. Opaque and fully transparent pixels need no division;
///     other pixels are decoded, divided by coverage and re-encoded. Time O(pixels), one output buffer.
/// </remarks>
internal static class NativeSceneCapturePixels
{
    private static readonly float[] DecodeTable = CreateDecodeTable();

    /// <summary>Converts owned swap-chain bytes in place, preserving displayed color while forcing ignored alpha opaque.</summary>
    /// <param name="bgra">Owned tightly packed top-down BGRA8 bytes, consumed by this conversion.</param>
    /// <param name="width">Positive captured physical width.</param>
    /// <param name="height">Positive captured physical height.</param>
    /// <param name="cancellationToken">Cancellation checked between pixel blocks and before returning.</param>
    /// <returns>The same array containing opaque RGBA8, with no second image-sized allocation.</returns>
    /// <remarks>
    ///     Composition swap chains use AlphaMode.Ignore. Dividing their color by alpha would change
    ///     the displayed image. Canceled conversion can leave this unpublished owned buffer partly converted.
    /// </remarks>
    internal static byte[] ToOpaqueRgbaInPlace(byte[] bgra, int width, int height, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bgra);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (checked((long)width * height * 4) != bgra.Length)
        {
            throw new ArgumentException("The pixel buffer does not match the image dimensions.", nameof(bgra));
        }

        for (var offset = 0; offset < bgra.Length; offset += 4)
        {
            if ((offset & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            (bgra[offset], bgra[offset + 2]) = (bgra[offset + 2], bgra[offset]);
            bgra[offset + 3] = 255;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return bgra;
    }

    /// <summary>Returns a new tightly packed top-down straight-alpha RGBA8 buffer.</summary>
    /// <param name="bgra">Tightly packed top-down premultiplied sRGB BGRA8 pixels.</param>
    /// <param name="width">Positive image width.</param>
    /// <param name="height">Positive image height.</param>
    /// <returns>An owned buffer of the same length.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="ArgumentException">The buffer length does not match the dimensions.</exception>
    internal static byte[] ToStraightRgba(ReadOnlySpan<byte> bgra, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (checked((long)width * height * 4) != bgra.Length)
        {
            throw new ArgumentException("The pixel buffer does not match the image dimensions.", nameof(bgra));
        }

        var rgba = new byte[bgra.Length];
        for (var offset = 0; offset < bgra.Length; offset += 4)
        {
            var alpha = bgra[offset + 3];
            if (alpha == 0)
            {
                continue;
            }

            if (alpha == 255)
            {
                rgba[offset] = bgra[offset + 2];
                rgba[offset + 1] = bgra[offset + 1];
                rgba[offset + 2] = bgra[offset];
            }
            else
            {
                var coverage = alpha / 255f;
                rgba[offset] = Unpremultiply(bgra[offset + 2], coverage);
                rgba[offset + 1] = Unpremultiply(bgra[offset + 1], coverage);
                rgba[offset + 2] = Unpremultiply(bgra[offset], coverage);
            }

            rgba[offset + 3] = alpha;
        }

        return rgba;
    }

    /// <summary>Divides one premultiplied encoded channel by coverage in linear light.</summary>
    /// <param name="encoded">sRGB-encoded premultiplied channel.</param>
    /// <param name="coverage">Alpha in (0,1).</param>
    /// <returns>The re-encoded straight channel, clamped to the unit interval.</returns>
    private static byte Unpremultiply(byte encoded, float coverage)
    {
        var linear = Math.Min(DecodeTable[encoded] / coverage, 1f);
        var srgb = linear <= 0.0031308f ? linear * 12.92f : 1.055f * MathF.Pow(linear, 1f / 2.4f) - 0.055f;
        return (byte)Math.Clamp((int)MathF.Round(srgb * 255f), 0, 255);
    }

    /// <summary>Builds the exact sRGB-to-linear transfer for every byte value.</summary>
    /// <returns>A 256-entry linear table.</returns>
    private static float[] CreateDecodeTable()
    {
        var table = new float[256];
        for (var value = 0; value < table.Length; value++)
        {
            var c = value / 255f;
            table[value] = c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        }

        return table;
    }
}
