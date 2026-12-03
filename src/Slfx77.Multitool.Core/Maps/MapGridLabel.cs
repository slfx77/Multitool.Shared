// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>One cell label a view may draw this frame (<see cref="MapGridDrawPlan" />).</summary>
/// <param name="Cell">The cell in the grid's own numbers, which the label shows as "column,row".</param>
/// <param name="Anchor">
///     The cell's top-left corner on screen, inset by <see cref="MapGridDrawPlan.LabelInsetFraction" /> of the smaller
///     cell side, in viewport DIPs; the label's measured bounds start there.
/// </param>
public readonly record struct MapGridLabel(MapGridCell Cell, MapPoint Anchor);
