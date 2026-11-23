namespace Slfx77.Multitool.Core.Media;

/// <summary>A tightly packed, top-left-origin image with straight-alpha, linear RGBA float32 pixels.</summary>
/// <remarks>
///     Each pixel occupies 16 bytes: four IEEE 754 binary32 channels in red, green, blue, alpha order,
///     each stored little-endian. Color producers decode transfer functions before constructing this image;
///     data textures keep their channel interpretation. Alpha is independent and is never premultiplied.
///     The producer retains memory ownership and must keep the buffer alive and unchanged while consumers use it.
///     This boundary checks the buffer dimensions, not individual channel values.
/// </remarks>
public sealed class LinearRgbaImage
{
    /// <summary>Creates a linear image by borrowing an exact pixel payload without copying or changing its owner.</summary>
    /// <param name="width">The positive pixel width.</param>
    /// <param name="height">The positive pixel height.</param>
    /// <param name="rgba">Exactly width times height times 16 bytes of little-endian float32 RGBA.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="ArgumentException">The pixel buffer length does not match the dimensions.</exception>
    /// <exception cref="OverflowException">The declared payload exceeds signed 64-bit byte accounting.</exception>
    public LinearRgbaImage(int width, int height, ReadOnlyMemory<byte> rgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (checked((long)width * height * 16) != rgba.Length)
        {
            throw new ArgumentException("The linear RGBA buffer does not match the image dimensions.", nameof(rgba));
        }

        Width = width;
        Height = height;
        Pixels = rgba;
    }

    /// <summary>Gets the image width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the image height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the borrowed little-endian float32 RGBA buffer; its producer retains memory ownership.</summary>
    public ReadOnlyMemory<byte> Pixels { get; }
}
