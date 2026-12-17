// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>The integer column and row of one cell of a <see cref="MapGrid" />, such as an exterior cell's grid position.</summary>
/// <param name="Column">The cell column, increasing with map X.</param>
/// <param name="Row">The cell row, following the grid's row direction.</param>
public readonly record struct MapGridCell(int Column, int Row);
