// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>The one map from a viewport pixel to the screen background texel drawn there.</summary>
/// <remarks>
///     Per axis, pixel <c>p</c> of a viewport <c>V</c> pixels long shows texel <c>((2p + 1) I) / (2V)</c> of an image
///     <c>I</c> texels long, in integers with the division rounding down: the texel under the pixel's center, nearest
///     sampling with no filtering. An image of the viewport's own length maps texel for pixel. The renderer's shader
///     evaluates the same expression in 32-bit unsigned integers, which cannot overflow within the limits
///     (at most 32,767 times 4,096, under 2^27); CPU references and tests call this method.
/// </remarks>
public static class ScreenBackgroundSampling
{
    /// <summary>Maps one viewport pixel to the image texel drawn there, along one axis.</summary>
    /// <param name="pixel">The pixel, 0 to <paramref name="viewportLength" /> - 1.</param>
    /// <param name="viewportLength">
    ///     The viewport's length in pixels, 1 to <see cref="ScreenBackgroundRequest.MaximumViewportDimension" />.
    /// </param>
    /// <param name="imageLength">The image's length in texels, 1 to <see cref="ScreenBackgroundImage.MaximumDimension" />.</param>
    /// <returns>The texel, 0 to <paramref name="imageLength" /> - 1.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An argument is outside its range.</exception>
    public static int SourceIndex(int pixel, int viewportLength, int imageLength)
    {
        if (viewportLength is < 1 or > ScreenBackgroundRequest.MaximumViewportDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportLength));
        }

        if (imageLength is < 1 or > ScreenBackgroundImage.MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(imageLength));
        }

        if ((uint)pixel >= (uint)viewportLength)
        {
            throw new ArgumentOutOfRangeException(nameof(pixel));
        }

        return (int)((2L * pixel + 1) * imageLength / (2L * viewportLength));
    }
}
