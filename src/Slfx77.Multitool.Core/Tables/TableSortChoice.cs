// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     One entry of a table's sort menu (<see cref="TableSortMenu" />): a column to sort by, or a direction for the
///     sorted column.
/// </summary>
/// <param name="ColumnId">The column a column entry sorts by, or null for a direction entry.</param>
/// <param name="Ascending">The direction a direction entry chooses, or null for a column entry.</param>
/// <param name="CaptionKey">The string-catalog key of the entry's caption: the column's caption or the direction's.</param>
/// <param name="IsChecked">Whether the entry is the column sorted by, or the direction in effect.</param>
/// <param name="IsEnabled">Whether the entry can be chosen; a direction can only while a column is sorted.</param>
public sealed record TableSortChoice(
    string? ColumnId,
    bool? Ascending,
    string CaptionKey,
    bool IsChecked,
    bool IsEnabled);
