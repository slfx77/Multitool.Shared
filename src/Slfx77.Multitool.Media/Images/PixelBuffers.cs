namespace Slfx77.Multitool.Media.Images;

/// <summary>Converts decoded source pixels to the premultiplied BGRA used by WinUI surfaces.</summary>
/// <remarks>Owned AWT/NMT adaptation under the repository's 0BSD license; source provenance is recorded in NOTICE.md.</remarks>
public static class PixelBuffers
{
    /// <summary>Converts complete straight-alpha RGBA pixels without allowing hidden RGB to leak through alpha.</summary>
    /// <param name="rgba">Complete four-byte pixels in red, green, blue, alpha order.</param>
    /// <returns>A new equally sized premultiplied BGRA buffer.</returns>
    /// <exception cref="ArgumentException">The input ends with an incomplete pixel.</exception>
    public static byte[] PremultiplyRgba(ReadOnlySpan<byte> rgba)
    {
        if (rgba.Length % 4 != 0) throw new ArgumentException("RGBA data must contain complete pixels.", nameof(rgba));
        var bgra = new byte[rgba.Length];
        for (var index = 0; index < rgba.Length; index += 4)
        {
            var alpha = rgba[index + 3];
            if (alpha == 0) continue;
            if (alpha == byte.MaxValue)
            {
                bgra[index] = rgba[index + 2];
                bgra[index + 1] = rgba[index + 1];
                bgra[index + 2] = rgba[index];
                bgra[index + 3] = alpha;
                continue;
            }
            bgra[index] = (byte)(rgba[index + 2] * alpha / 255);
            bgra[index + 1] = (byte)(rgba[index + 1] * alpha / 255);
            bgra[index + 2] = (byte)(rgba[index] * alpha / 255);
            bgra[index + 3] = alpha;
        }
        return bgra;
    }

    /// <summary>Converts complete opaque RGB pixels to premultiplied BGRA with full alpha.</summary>
    /// <param name="rgb">Complete three-byte pixels in red, green, blue order.</param>
    /// <returns>A new BGRA buffer containing one opaque pixel per source pixel.</returns>
    /// <exception cref="ArgumentException">The input ends with an incomplete pixel.</exception>
    /// <exception cref="OverflowException">The expanded pixel count cannot fit in a managed buffer.</exception>
    public static byte[] OpaqueRgb(ReadOnlySpan<byte> rgb)
    {
        if (rgb.Length % 3 != 0) throw new ArgumentException("RGB data must contain complete pixels.", nameof(rgb));
        var bgra = new byte[checked(rgb.Length / 3 * 4)];
        for (var source = 0; source < rgb.Length; source += 3)
        {
            var target = source / 3 * 4;
            bgra[target] = rgb[source + 2];
            bgra[target + 1] = rgb[source + 1];
            bgra[target + 2] = rgb[source];
            bgra[target + 3] = byte.MaxValue;
        }
        return bgra;
    }
}
