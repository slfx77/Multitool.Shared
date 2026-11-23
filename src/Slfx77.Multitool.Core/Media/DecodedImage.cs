namespace Slfx77.Multitool.Core.Media;

/// <summary>A tightly packed, top-left-origin image with straight-alpha RGBA8 pixels.</summary>
public sealed class DecodedImage
{
    /// <summary>Creates a normalized image after verifying the pixel-buffer dimensions.</summary>
    /// <param name="width">The positive pixel width.</param>
    /// <param name="height">The positive pixel height.</param>
    /// <param name="rgba">Exactly width times height times four bytes.</param>
    public DecodedImage(int width, int height, ReadOnlyMemory<byte> rgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (checked((long)width * height * 4) != rgba.Length)
        {
            throw new ArgumentException("The RGBA buffer does not match the image dimensions.", nameof(rgba));
        }

        Width = width;
        Height = height;
        Pixels = rgba;
    }

    /// <summary>The pixel width.</summary>
    public int Width { get; }

    /// <summary>The pixel height.</summary>
    public int Height { get; }

    /// <summary>The read-only RGBA8 pixel buffer; the producer retains its memory ownership.</summary>
    public ReadOnlyMemory<byte> Pixels { get; }
}
