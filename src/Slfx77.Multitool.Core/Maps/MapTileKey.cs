// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Identifies one raster tile of an <see cref="IMapRasterTileSource" />: its level and its column and row there.</summary>
/// <param name="Level">The index into the source's level list.</param>
/// <param name="Column">The tile column within the level.</param>
/// <param name="Row">The tile row within the level.</param>
public readonly record struct MapTileKey(int Level, int Column, int Row);
