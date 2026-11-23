// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The byte layout of a palette light table.</summary>
public enum ScenePaletteLightTableLayout
{
    /// <summary>Rows of 256 eight-bit palette indices.</summary>
    IndexRemap,

    /// <summary>Rows of little-endian 16-bit color codes, Columns per row.</summary>
    ColorCodes,

    /// <summary>
    ///     Three channels (red, green, blue) of level-major 32 x 32 little-endian 32-bit entries, already in their x555
    ///     field positions.
    /// </summary>
    ChannelTables,

    /// <summary>Levels of 4,096 little-endian 16-bit RGB444 codes.</summary>
    PackedCodes
}
