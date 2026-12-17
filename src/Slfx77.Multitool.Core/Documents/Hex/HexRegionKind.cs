// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>How a region's bytes, minimap band and legend swatch are drawn.</summary>
public enum HexRegionKind
{
    /// <summary>Recognized data: its base color, fitted to the theme, colors the bytes, the band and the swatch.</summary>
    Data,

    /// <summary>
    ///     Unrecognized bytes: the muted ASCII text color for the bytes and the minimap's track color for the band, so
    ///     its swatch needs an edge.
    /// </summary>
    Gap,

    /// <summary>Bytes that must stand out (BMT's record signatures): the theme's ink for the bytes and the band.</summary>
    Emphasis
}
