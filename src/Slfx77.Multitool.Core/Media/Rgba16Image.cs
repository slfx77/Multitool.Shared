namespace Slfx77.Multitool.Core.Media;

/// <summary>A tightly packed, top-left-origin image with straight-alpha, unsigned normalized sixteen-bit RGBA pixels.</summary>
/// <remarks>
///     Each pixel occupies eight bytes: red, green, blue and alpha unsigned sixteen-bit integers, each little-endian.
///     Values represent their exact normalized fraction over 65535. This boundary does not apply a color transfer
///     function, premultiply alpha or erase color at zero alpha. The producer owns the memory and must keep it alive
///     and unchanged while consumers use this immutable description.
/// </remarks>
public sealed class Rgba16Image
{
    /// <summary>Borrows an exact RGBA16 payload without copying pixels or changing their ownership.</summary>
    /// <param name="width">The positive pixel width.</param>
    /// <param name="height">The positive pixel height.</param>
    /// <param name="rgba">Exactly width times height times eight bytes of little-endian unsigned RGBA samples.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="ArgumentException">The pixel buffer length does not match the dimensions.</exception>
    /// <exception cref="OverflowException">The declared payload exceeds signed 64-bit byte accounting.</exception>
    public Rgba16Image(int width, int height, ReadOnlyMemory<byte> rgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (checked((long)width * height * 8) != rgba.Length)
        {
            throw new ArgumentException("The RGBA16 buffer does not match the image dimensions.", nameof(rgba));
        }

        Width = width;
        Height = height;
        Pixels = rgba;
    }

    /// <summary>Gets the image width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the image height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the borrowed little-endian unsigned RGBA16 buffer; its producer retains memory ownership.</summary>
    public ReadOnlyMemory<byte> Pixels { get; }
}
