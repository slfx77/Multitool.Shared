// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>A colored byte range [Start, End) that a host supplies, with a label for tooltips.</summary>
/// <param name="Start">The first byte, zero or more.</param>
/// <param name="End">The byte after the last one (exclusive); equal to Start for an empty region.</param>
/// <param name="Label">The region's name, shown in its minimap band's tooltip.</param>
/// <param name="BaseColor">The host's base color, the same in every theme; the palette fits it to the theme.</param>
/// <param name="Kind">How the region is drawn.</param>
/// <remarks><see cref="HexRegionSet.Create" /> checks the range and the label.</remarks>
public sealed record HexRegion(
    long Start,
    long End,
    string Label,
    ArgbColor BaseColor,
    HexRegionKind Kind = HexRegionKind.Data)
{
    /// <summary>The number of bytes covered.</summary>
    public long Length => End - Start;

    /// <summary>Whether the region covers a byte.</summary>
    /// <param name="offset">The byte's offset.</param>
    /// <returns>True when Start &lt;= offset &lt; End.</returns>
    public bool Contains(long offset) => offset >= Start && offset < End;
}
