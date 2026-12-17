using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Creates WinUI images from validated pixel buffers on the presentation thread.</summary>
/// <remarks>Owned AWT/NMT adaptation under the repository's 0BSD license; source provenance is recorded in NOTICE.md.</remarks>
public static class BitmapHelper
{
    /// <summary>Converts decoded RGBA off the UI thread before bitmap construction.</summary>
    public static byte[] ToPremultipliedBgra(ReadOnlySpan<byte> rgba)
    {
        return PixelBuffers.PremultiplyRgba(rgba);
    }

    /// <summary>Copies exactly one premultiplied BGRA image into a new WinUI bitmap.</summary>
    /// <exception cref="ArgumentException">The buffer does not match the positive dimensions.</exception>
    public static WriteableBitmap CreateFromBgra(int width, int height, ReadOnlySpan<byte> bgra)
    {
        ValidateDimensions(width, height, bgra.Length, 4);
        var bitmap = new WriteableBitmap(width, height);
        using var stream = bitmap.PixelBuffer.AsStream();
        stream.Write(bgra);
        bitmap.Invalidate();
        return bitmap;
    }

    /// <summary>Displays straight RGBA after premultiplying alpha; the original buffer remains unchanged.</summary>
    public static WriteableBitmap CreateFromRgba(int width, int height, ReadOnlySpan<byte> rgba)
    {
        ValidateDimensions(width, height, rgba.Length, 4);
        return CreateFromBgra(width, height, PixelBuffers.PremultiplyRgba(rgba));
    }

    /// <summary>Displays opaque RGB after adding alpha and reordering color channels.</summary>
    public static WriteableBitmap CreateFromRgb(int width, int height, ReadOnlySpan<byte> rgb)
    {
        ValidateDimensions(width, height, rgb.Length, 3);
        return CreateFromBgra(width, height, PixelBuffers.OpaqueRgb(rgb));
    }

    /// <summary>Rejects invalid dimensions and mismatched input before allocating a native bitmap.</summary>
    private static void ValidateDimensions(int width, int height, int length, int channels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if ((long)width * height * channels != length)
        {
            throw new ArgumentException("Pixel data does not match the image dimensions.", nameof(length));
        }
    }
}
