// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Fits straight-alpha RGBA artwork using integer enlargement and alpha-weighted box reduction.</summary>
/// <remarks>
///     Small images enlarge only by a whole factor. Larger images use disjoint integer source boxes,
///     weighting encoded RGB values by alpha to prevent hidden key colors from bleeding into visible pixels.
///     This policy does not linearize colors, premultiply the result or change the caller's pixels.
/// </remarks>
public static class ImageThumbnailFitter
{
    /// <summary>
    /// Bounds a Files gallery bitmap without baking in an enlargement. The realized tile chooses a
    /// whole-pixel zoom after slider changes, including when the well is smaller than the default cell.
    /// </summary>
    /// <param name="image">Straight-alpha pixels owned by the caller.</param>
    /// <param name="maximumPixels">Maximum physical edge across all slider positions at this display scale.</param>
    /// <param name="cancellationToken">Cancels even when the input already fits.</param>
    /// <returns>The original image when it fits, or an alpha-weighted reduction.</returns>
    public static DecodedImage FitForGallery(DecodedImage image, int maximumPixels, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        cancellationToken.ThrowIfCancellationRequested();
        return image.Width <= maximumPixels && image.Height <= maximumPixels
            ? image
            : Fit(image, maximumPixels, cancellationToken);
    }

    /// <summary>Fits an image inside a square while preserving the gallery's pixel-art scaling policy.</summary>
    /// <param name="image">Validated tightly packed pixels, borrowed and unchanged throughout the operation.</param>
    /// <param name="cellPixels">The positive maximum output width and height.</param>
    /// <param name="cancellationToken">Cancels before allocation, during pixel processing and before publication.</param>
    /// <returns>The original image when no resizing is needed, otherwise one independently owned pixel buffer.</returns>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested cell edge is not positive.</exception>
    /// <exception cref="OverflowException">The output byte count cannot fit a managed pixel buffer.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before completion.</exception>
    /// <remarks>
    ///     Reduction dimensions use round-to-even with a minimum of one pixel. Box channel quotients
    ///     truncate toward zero; fully transparent boxes produce zero in all four channels. A no-resize result
    ///     retains the original memory ownership, so callers must retain that input for as long as they use it.
    /// </remarks>
    public static DecodedImage Fit(DecodedImage image, int cellPixels, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
        cancellationToken.ThrowIfCancellationRequested();

        var longest = Math.Max(image.Width, image.Height);
        if (longest <= cellPixels)
        {
            var factor = cellPixels / longest;
            if (factor <= 1)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return image;
            }

            return Enlarge(image, factor, cancellationToken);
        }

        var scale = (double)cellPixels / longest;
        var width = Math.Max(1, (int)Math.Round(image.Width * scale));
        var height = Math.Max(1, (int)Math.Round(image.Height * scale));
        return Reduce(image, width, height, cancellationToken);
    }

    /// <summary>Allocates one checked output and delegates whole-pixel replication to the common upscaler.</summary>
    /// <param name="image">The validated borrowed source pixels.</param>
    /// <param name="factor">The admitted whole enlargement factor greater than one.</param>
    /// <param name="cancellationToken">Cancels before allocation, during replication and before publication.</param>
    /// <returns>Independently owned pixels with unchanged channel order and alpha.</returns>
    private static DecodedImage Enlarge(DecodedImage image, int factor, CancellationToken cancellationToken)
    {
        var width = checked(image.Width * factor);
        var height = checked(image.Height * factor);
        var length = checked(width * height * NearestNeighborUpscaler.BytesPerPixel);
        cancellationToken.ThrowIfCancellationRequested();
        var pixels = new byte[length];
        NearestNeighborUpscaler.Upscale(image.Pixels.Span, image.Width, image.Height, factor, pixels,
            false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, pixels);
    }

    /// <summary>Averages disjoint source boxes while keeping hidden RGB out of visible edge colors.</summary>
    /// <param name="image">The validated borrowed source pixels.</param>
    /// <param name="width">The positive reduced output width.</param>
    /// <param name="height">The positive reduced output height.</param>
    /// <param name="cancellationToken">Cancels before allocation, during source traversal and before publication.</param>
    /// <returns>One owned pixel buffer containing straight-alpha box averages.</returns>
    private static DecodedImage Reduce(DecodedImage image, int width, int height, CancellationToken cancellationToken)
    {
        var length = checked(width * height * NearestNeighborUpscaler.BytesPerPixel);
        cancellationToken.ThrowIfCancellationRequested();
        var pixels = new byte[length];
        var source = image.Pixels.Span;
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var top = (int)((long)y * image.Height / height);
            var bottom = Math.Max(top + 1, (int)((long)(y + 1) * image.Height / height));
            for (var x = 0; x < width; x++)
            {
                var left = (int)((long)x * image.Width / width);
                var right = Math.Max(left + 1, (int)((long)(x + 1) * image.Width / width));
                var (red, green, blue, alpha) = Accumulate(source, image.Width, left, top, right, bottom,
                    cancellationToken);
                var count = (long)(right - left) * (bottom - top);
                var target = (y * width + x) * NearestNeighborUpscaler.BytesPerPixel;
                pixels[target] = alpha > 0 ? (byte)(red / alpha) : (byte)0;
                pixels[target + 1] = alpha > 0 ? (byte)(green / alpha) : (byte)0;
                pixels[target + 2] = alpha > 0 ? (byte)(blue / alpha) : (byte)0;
                pixels[target + 3] = (byte)(alpha / count);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, pixels);
    }

    /// <summary>Totals encoded channels with cancellation at every source row and at most 1,024 pixels apart.</summary>
    /// <param name="pixels">The unchanged tightly packed source RGBA pixels.</param>
    /// <param name="width">The source row width in pixels.</param>
    /// <param name="left">The inclusive source column boundary.</param>
    /// <param name="top">The inclusive source row boundary.</param>
    /// <param name="right">The exclusive source column boundary.</param>
    /// <param name="bottom">The exclusive source row boundary.</param>
    /// <param name="cancellationToken">Cancels bounded portions of source traversal.</param>
    /// <returns>RGB sums weighted by alpha and the unweighted alpha sum for the source box.</returns>
    private static (long Red, long Green, long Blue, long Alpha) Accumulate(ReadOnlySpan<byte> pixels, int width,
        int left, int top, int right, int bottom, CancellationToken cancellationToken)
    {
        long red = 0, green = 0, blue = 0, alpha = 0;
        for (var y = top; y < bottom; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = y * width * NearestNeighborUpscaler.BytesPerPixel;
            for (var x = left; x < right; x++)
            {
                if (((x - left) & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var offset = row + x * NearestNeighborUpscaler.BytesPerPixel;
                var value = pixels[offset + 3];
                red += pixels[offset] * value;
                green += pixels[offset + 1] * value;
                blue += pixels[offset + 2] * value;
                alpha += value;
            }
        }

        return (red, green, blue, alpha);
    }
}
