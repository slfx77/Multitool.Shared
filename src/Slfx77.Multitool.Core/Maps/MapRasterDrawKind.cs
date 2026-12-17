// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     What a raster draw is, which decides its filter when it is shrunk far (<see cref="MapRasterSampling.Choose" />
///     ).
/// </summary>
public enum MapRasterDrawKind
{
    /// <summary>A raster placed on a layer (<see cref="MapLayer.Rasters" />), drawn whole at every zoom.</summary>
    Placed,

    /// <summary>The tile of a tiled level that one tile covers whole, drawn as the whole level at every zoom.</summary>
    SingleTile,

    /// <summary>A tile of a level of several tiles; shrunk far only as a transient stand-in after a zoom-out.</summary>
    Tile
}
