// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Slider step four retains the host's layout. Zero is reserved for the details table.</summary>
internal static class ThumbnailSize
{
    internal const double FileWidth = 112;
    internal const int MaximumStep = 8;

    internal static int FileArtworkPixels(double scale)
    {
        var dpiScale = double.IsFinite(scale) && scale > 0 ? scale : 1;
        return (int)Math.Clamp(Math.Ceiling(Width(FileWidth, MaximumStep) * dpiScale), 1, 1024);
    }

    internal static double Width(double normal, int step)
    {
        var compact = Math.Min(80, normal * .8);
        return Math.Round(step <= 4 ? compact + (normal - compact) * (step - 1) / 3 : normal + (step - 4) * 24);
    }
}
