// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Refines ordinary vector interpolation with actual stored images on one unchanged key branch.</summary>
/// <remarks>
///     The source evaluates weighted interpolation in binary64 and stores Float32. The destination
///     uses a stored Float32 fraction and either weighted or difference-form Lerp, including fused operations.
///     Interval operations enclose binary64 rounding; optional Float32 stores include both rounded and fused
///     results. Work and auxiliary storage are constant per lane. This does not change keys or playback times.
/// </remarks>
internal static class ModelGltfHierarchyVectorImages
{
    /// <summary>Retains actual stored source and destination ranges on one unchanged interpolation branch.</summary>
    /// <param name="keys">The original bracketing Float32 key times.</param>
    /// <param name="window">An inclusive subdomain of that unchanged key interval.</param>
    /// <param name="values">Original first and last values of one translation or scale lane.</param>
    /// <param name="source">Receives the source's binary64 weighted interpolation followed by its Float32 store.</param>
    /// <param name="destination">Receives both qualified destination Lerp images, including fused schedules.</param>
    /// <returns>False for invalid inputs or nonfinite intermediate images; outputs remain unpublished on failure.</returns>
    internal static bool TryImages((float First, float Last) keys, (float First, float Last) window,
        (float First, float Last) values, out B source, out B destination)
    {
        source = destination = default;
        if (!SceneTrsVectorBounds.TryImage(keys, window, values, true, out var sourceImage) ||
            !SceneTrsVectorBounds.TryImage(keys, window, values, false, out var destinationImage))
        {
            return false;
        }

        source = sourceImage;
        destination = destinationImage;
        return true;
    }
}
