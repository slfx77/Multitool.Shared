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
    ///     At this zoom an axis could need more than <see cref="MapGridDrawPlan.MaximumLinesPerAxis" /> lines, at some
    ///     pan if not at this one, so no line is drawn.
    /// </summary>
    OverLineCap,

    /// <summary>
    ///     Not even the view's range padded by one cell each side reaches the grid's cell bounds, so no line is drawn.
    /// </summary>
    OutsideBounds,

    /// <summary>
    ///     A line index of the view does not fit a 32-bit cell number, so neither lines nor labels are drawn.
    /// </summary>
    Unrepresentable
}
