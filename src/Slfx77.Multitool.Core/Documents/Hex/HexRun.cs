// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     One stretch of the hex or ASCII column drawn in one color, as <see cref="HexRunPlanner" /> plans it. The view
///     maps it to a text run and a brush and nothing more.
/// </summary>
/// <param name="Text">
///     The run's characters: "XX " cells in the hex column, one character per byte in the ASCII column, a line feed
///     where a row ends inside the run, and "   " padding cells at the end of a short last hex row.
/// </param>
/// <param name="Start">The source offset of the run's first byte; for a run of padding only, the offset after the last byte.</param>
/// <param name="ByteCount">How many bytes the run shows; zero for a run of padding only.</param>
/// <param name="Foreground">
///     The run's color, already fitted by the palette: the region's text color or the search match color. Null for a
///     plain run, which takes the column's own color (the plain byte or ASCII color, the system's under High Contrast).
/// </param>
/// <param name="Region">The region that colors the run, or null for a plain run or a search match.</param>
/// <param name="IsHighlight">Whether the run is part of the current search match or highlighted bytes.</param>
public sealed record HexRun(
    string Text,
    long Start,
    int ByteCount,
    ArgbColor? Foreground,
    HexRegion? Region,
    bool IsHighlight);
