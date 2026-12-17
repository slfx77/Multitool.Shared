using Microsoft.UI.Xaml.Media.Imaging;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Replaces only Windows pixel conversion and bitmap creation in portable loader ownership tests.</summary>
/// <remarks>These tests make no claim about color conversion, native bitmap allocation or rendered output.</remarks>
internal static class BitmapHelper
{
    /// <summary>Copies the fitted image payload to stand in for the production conversion buffer.</summary>
    /// <param name="pixels">The production decoder's owned fitted RGBA pixels.</param>
    /// <returns>A distinct buffer so the loader retains the same ownership shape as native conversion.</returns>
    public static byte[] ToPremultipliedBgra(ReadOnlySpan<byte> pixels)
    {
        return pixels.ToArray();
    }

    /// <summary>Creates an opaque image object without allocating native bitmap resources.</summary>
    /// <param name="width">Decoded image width.</param>
    /// <param name="height">Decoded image height.</param>
    /// <param name="pixels">The detached conversion buffer, validated for its expected pixel length.</param>
    /// <returns>A placeholder with the production image dimensions.</returns>
    public static WriteableBitmap CreateFromBgra(int width, int height, byte[] pixels)
    {
        if (pixels.Length != checked(width * height * 4))
        {
            throw new ArgumentException("The fitted pixel buffer has an unexpected length.", nameof(pixels));
        }

        return new WriteableBitmap(width, height);
    }
}
