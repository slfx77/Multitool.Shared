// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     A grid's lines and label geometry for one frame, as <see cref="MapGridDrawPlan.Build" /> decides them.
/// </summary>
/// <remarks>
///     Line indices count edges from the grid origin along each axis: index <c>i</c> is the edge at
///     <c>Origin + i * CellWidth</c> (columns) or <c>Origin + i * CellHeight</c> (rows), whatever the grid's numbering
///     direction. Vertical lines run from the first to the last row edge and horizontal lines from the first to the last
///     column edge. The range is the padded visible range clipped to the grid's cell bounds; it is reported for every
///     state but <see cref="MapGridLineState.OutsideBounds" /> and <see cref="MapGridLineState.Unrepresentable" />
///     (where it is zero), and drawn only when <see cref="Lines" /> is <see cref="MapGridLineState.Drawn" />.
/// </remarks>
/// <param name="Lines">Whether the lines are drawn this frame.</param>
/// <param name="FirstColumnLine">The index of the first vertical line.</param>
/// <param name="LastColumnLine">The index of the last vertical line, inclusive.</param>
/// <param name="FirstRowLine">The index of the first horizontal line.</param>
/// <param name="LastRowLine">The index of the last horizontal line, inclusive.</param>
/// <param name="LabelStride">
///     The power-of-two step between labeled column and row numbers; zero when no label is planned this frame.
/// </param>
/// <param name="LabelWidth">The widest label text in DIPs that fits inside a cell's inset; zero without labels.</param>
/// <param name="LabelHeight">The tallest label text in DIPs that fits inside a cell's inset; zero without labels.</param>
public readonly record struct MapGridLayout(
    MapGridLineState Lines,
    long FirstColumnLine,
    long LastColumnLine,
    long FirstRowLine,
    long LastRowLine,
    int LabelStride,
    double LabelWidth,
    double LabelHeight);
