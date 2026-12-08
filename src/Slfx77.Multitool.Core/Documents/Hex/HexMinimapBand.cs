// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>One band of the minimap strip: neighboring pixel rows that draw in the same color.</summary>
/// <param name="Top">The band's top in canvas pixels.</param>
/// <param name="Height">The band's height in canvas pixels; the last band ends at the canvas height.</param>
/// <param name="Color">
///     The band's opaque color, already fitted by the palette: <see cref="HexViewPalette.RegionMark" /> of the region,
///     or the track where no region covers the rows.
/// </param>
/// <param name="Region">The region of the band's first pixel row, for its tooltip; null where no region covers it.</param>
/// <param name="Start">The first source offset the band's pixel rows cover.</param>
/// <param name="End">The source offset after the last byte the band's pixel rows cover (exclusive).</param>
public sealed record HexMinimapBand(
    double Top,
    double Height,
    ArgbColor Color,
    HexRegion? Region,
    long Start,
    long End);
