// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Images;

/// <summary>How a gallery displays decoded artwork. This never changes the bitmap or its cache key.</summary>
public enum ThumbnailArtworkMode
{
    /// <summary>Fit the available well with the current theme background.</summary>
    Default,
    /// <summary>Show transparent model renders against a neutral background.</summary>
    Model,
    /// <summary>Enlarge a small texture by whole physical pixels per source pixel.</summary>
    PixelArt
}

internal static class ThumbnailArtworkLayout
{
    // Bound the extra realized bitmap to at most 4 MiB. Only an exact integral fit replaces the original.
    internal static int DisplayFactor(int pixelsWide, int pixelsHigh, double width, double height, double scale)
    {
        var w = Math.Round(width * scale);
        var h = Math.Round(height * scale);
        if (pixelsWide <= 0 || pixelsHigh <= 0 || !(w > 0 && w <= 1024 && h > 0 && h <= 1024))
        {
            return 1;
        }

        var factor = (int)w / pixelsWide;
        return factor > 1 && w == pixelsWide * factor && h == (long)pixelsHigh * factor ? factor : 1;
    }

    internal static (double Left, double Top, double Width, double Height) Fit(
        ThumbnailArtworkMode mode, int pixelsWide, int pixelsHigh, double width, double height, double scale)
    {
        if (mode != ThumbnailArtworkMode.PixelArt || pixelsWide <= 0 || pixelsHigh <= 0 ||
            !double.IsFinite(scale) || scale <= 0)
        {
            return (0, 0, width, height);
        }

        // WinUI rounds the available DIPs to device pixels. Center on a pixel boundary too.
        var physicalWidth = Math.Round(width * scale);
        var physicalHeight = Math.Round(height * scale);
        var factor = Math.Floor(Math.Min(physicalWidth / pixelsWide, physicalHeight / pixelsHigh));
        if (factor < 1)
        {
            // Larger images still use the Image control's uniform downsampling.
            return (0, 0, width, height);
        }

        var w = pixelsWide * factor;
        var h = pixelsHigh * factor;
        return (Math.Floor((physicalWidth - w) / 2) / scale, Math.Floor((physicalHeight - h) / 2) / scale,
            w / scale, h / scale);
    }
}
