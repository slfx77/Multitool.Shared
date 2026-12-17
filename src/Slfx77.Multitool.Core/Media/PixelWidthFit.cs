// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Media;

/// <summary>Sizes a pixel canvas across a pane whose height can scroll independently.</summary>
public static class PixelWidthFit
{
    /// <summary>Returns source-to-display scale in physical pixels. An unmeasured pane uses actual size.</summary>
    /// <param name="width">Positive source width in pixels.</param>
    /// <param name="viewportWidth">Available width in device-independent pixels.</param>
    /// <param name="rasterizationScale">Device pixels per device-independent pixel.</param>
    /// <param name="filtering">Allow continuous resampling instead of a whole multiple or reciprocal.</param>
    public static double Scale(int width, double viewportWidth, double rasterizationScale, bool filtering)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        VideoPresentationFit.ValidateRasterizationScale(rasterizationScale);
        double pixels = Math.Floor(viewportWidth * rasterizationScale);
        if (!double.IsFinite(pixels) || pixels < 1) return 1;
        double ratio = pixels / width;
        if (filtering) return ratio;
        return ratio < 1 ? 1 / Math.Ceiling(width / pixels) : Math.Floor(ratio);
    }

    /// <summary>Samples pixel centers into a smaller four-channel canvas without blending color or alpha.</summary>
    /// <param name="source">Tightly packed four-byte pixels, top to bottom.</param>
    /// <param name="width">Source width in pixels.</param>
    /// <param name="height">Source height in pixels.</param>
    /// <param name="targetWidth">Positive output width, at most the source width.</param>
    /// <param name="targetHeight">Positive output height, at most the source height.</param>
    /// <returns>Owned pixels in the input's channel order.</returns>
    public static byte[] Reduce(ReadOnlySpan<byte> source, int width, int height, int targetWidth, int targetHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetHeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetWidth, width);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(targetHeight, height);
        if (source.Length != checked(width * height * 4))
        {
            throw new ArgumentException("Expected a tightly packed four-channel image.", nameof(source));
        }

        var output = new byte[checked(targetWidth * targetHeight * 4)];
        for (int y = 0; y < targetHeight; y++)
        {
            int sy = (int)((2L * y + 1) * height / (2L * targetHeight));
            for (int x = 0; x < targetWidth; x++)
            {
                int sx = (int)((2L * x + 1) * width / (2L * targetWidth));
                source.Slice((sy * width + sx) * 4, 4).CopyTo(output.AsSpan((y * targetWidth + x) * 4));
            }
        }
        return output;
    }
}
