using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Implements the versioned poster recipe using integer coordinates and one owned output buffer.</summary>
internal static class VideoPosterPixels
{
    /// <summary>Fits admitted RGBA pixels without enlargement, preserving channels and alpha through nearest sampling.</summary>
    /// <param name="image">An already admitted frame whose pixels remain borrowed until this call returns.</param>
    /// <param name="maximumWidth">The validated positive poster width bound.</param>
    /// <param name="maximumHeight">The validated positive poster height bound.</param>
    /// <param name="cancellationToken">Cancels before allocation and between output rows.</param>
    /// <returns>An independently owned image, including when no resizing is needed.</returns>
    /// <remarks>Output dimensions use floor rounding with a minimum of one pixel. Each output coordinate
    /// samples the source at floor(output coordinate times source size divided by output size).</remarks>
    internal static DecodedImage Fit(DecodedImage image, int maximumWidth, int maximumHeight,
        CancellationToken cancellationToken)
    {
        var width = image.Width;
        var height = image.Height;
        if (width > maximumWidth || height > maximumHeight)
        {
            if ((long)width * maximumHeight > (long)height * maximumWidth)
            {
                height = Math.Max(1, (int)((long)height * maximumWidth / width));
                width = maximumWidth;
            }
            else
            {
                width = Math.Max(1, (int)((long)width * maximumHeight / height));
                height = maximumHeight;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var pixels = new byte[checked(width * height * 4)];
        var borrowed = image.Pixels.Span;
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceY = (int)((long)y * image.Height / height);
            for (var x = 0; x < width; x++)
            {
                var sourceX = (int)((long)x * image.Width / width);
                var sourceOffset = (sourceY * image.Width + sourceX) * 4;
                borrowed.Slice(sourceOffset, 4).CopyTo(pixels.AsSpan((y * width + x) * 4, 4));
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, pixels);
    }
}
