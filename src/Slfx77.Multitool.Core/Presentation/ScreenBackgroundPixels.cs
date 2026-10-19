// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>The rows a screen background source writes its image into, borrowed for one fill.</summary>
/// <remarks>
///     Each pixel is one <see cref="uint" />: red in bits 0 to 7, green in bits 8 to 15, blue in bits 16 to 23 and alpha
///     in bits 24 to 31, so its bytes in memory are R, G, B, A. The color bytes are display sRGB values, such as a
///     palette's own bytes, and reach the screen unchanged; alpha is ignored and the image is drawn opaque. Rows may lie
///     <see cref="RowStride" /> pixels apart, wider than the image: the pixels between rows belong to no row and are never
///     drawn. The memory is managed, owned by the caller and valid only for the call that lends it.
/// </remarks>
public readonly ref struct ScreenBackgroundPixels
{
    private readonly Span<uint> _pixels;

    /// <summary>Lends rows packed one after another, without padding.</summary>
    /// <param name="pixels">At least <paramref name="width" /> times <paramref name="height" /> pixels.</param>
    /// <param name="width">The image width, 1 to <see cref="ScreenBackgroundImage.MaximumDimension" />.</param>
    /// <param name="height">The image height, 1 to <see cref="ScreenBackgroundImage.MaximumDimension" />.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is outside its range.</exception>
    /// <exception cref="ArgumentException">The span is shorter than the rows.</exception>
    public ScreenBackgroundPixels(Span<uint> pixels, int width, int height) : this(pixels, width, height, width)
    {
    }

    /// <summary>Lends rows that start <paramref name="rowStride" /> pixels apart.</summary>
    /// <param name="pixels">At least (<paramref name="height" /> - 1) row strides plus one row of pixels.</param>
    /// <param name="width">The image width, 1 to <see cref="ScreenBackgroundImage.MaximumDimension" />.</param>
    /// <param name="height">The image height, 1 to <see cref="ScreenBackgroundImage.MaximumDimension" />.</param>
    /// <param name="rowStride">The distance between the starts of two rows in pixels, at least the width.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size or the stride is outside its range.</exception>
    /// <exception cref="ArgumentException">The span is shorter than the rows.</exception>
    public ScreenBackgroundPixels(Span<uint> pixels, int width, int height, int rowStride)
    {
        if (width is < 1 or > ScreenBackgroundImage.MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is < 1 or > ScreenBackgroundImage.MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(rowStride, width);
        if (pixels.Length < (long)(height - 1) * rowStride + width)
        {
            throw new ArgumentException("The pixel span is shorter than the image's rows.", nameof(pixels));
        }

        _pixels = pixels;
        Width = width;
        Height = height;
        RowStride = rowStride;
    }

    /// <summary>Gets the image width in pixels.</summary>
    public int Width { get; }

    /// <summary>Gets the image height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets the distance between the starts of two rows in pixels.</summary>
    public int RowStride { get; }

    /// <summary>Lends one row, top row first.</summary>
    /// <param name="y">The row, 0 to <see cref="Height" /> - 1.</param>
    /// <returns>Exactly <see cref="Width" /> pixels, left to right.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The row is outside the image.</exception>
    public Span<uint> Row(int y)
    {
        if ((uint)y >= (uint)Height)
        {
            throw new ArgumentOutOfRangeException(nameof(y));
        }

        return _pixels.Slice(y * RowStride, Width);
    }

    /// <summary>Packs one opaque pixel in the layout <see cref="Row" /> holds.</summary>
    /// <param name="red">The display sRGB red byte.</param>
    /// <param name="green">The display sRGB green byte.</param>
    /// <param name="blue">The display sRGB blue byte.</param>
    /// <returns>Red, green and blue in bits 0 to 23 and an alpha of 255.</returns>
    public static uint Pack(byte red, byte green, byte blue)
    {
        return red | ((uint)green << 8) | ((uint)blue << 16) | 0xFF000000u;
    }
}
