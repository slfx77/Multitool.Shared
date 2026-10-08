// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>A rendered view raster and whether everything it should show had finished streaming.</summary>
public sealed class MapViewRaster
{
    /// <summary>Retains the rendered raster and its completeness.</summary>
    /// <param name="raster">The rendered image placed over the requested area.</param>
    /// <param name="isComplete">False when content was still loading; views request again until complete.</param>
    /// <exception cref="ArgumentNullException">The raster is null.</exception>
    public MapViewRaster(MapRaster raster, bool isComplete)
    {
        ArgumentNullException.ThrowIfNull(raster);
        Raster = raster;
        IsComplete = isComplete;
    }

    /// <summary>Gets the rendered raster.</summary>
    public MapRaster Raster { get; }

    /// <summary>Gets whether all content had finished streaming when the raster was rendered.</summary>
    public bool IsComplete { get; }
}
