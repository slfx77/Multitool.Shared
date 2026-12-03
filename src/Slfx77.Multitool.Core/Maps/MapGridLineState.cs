// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Whether a view draws a grid's lines this frame, and why not (<see cref="MapGridDrawPlan" />).</summary>
/// <remarks>Lines are drawn all or nothing: no state draws part of the needed range.</remarks>
public enum MapGridLineState
{
    /// <summary>Every unit line of the planned range is drawn.</summary>
    Drawn,

    /// <summary>
    ///     Neighboring lines would be closer than <see cref="MapGridDrawPlan.MinimumLineSpacing" /> DIPs, where they
    ///     read as a tint rather than as cells, so no line is drawn.
    /// </summary>
    Unresolved,

    /// <summary>
    ///     An axis would need more than <see cref="MapGridDrawPlan.MaximumLinesPerAxis" /> lines, so no line is drawn.
    /// </summary>
    OverLineCap,

    /// <summary>The view shows no part of the grid's cell bounds, so no line is drawn.</summary>
    OutsideBounds,

    /// <summary>
    ///     A line index of the view does not fit a 32-bit cell number, so neither lines nor labels are drawn.
    /// </summary>
    Unrepresentable
}
