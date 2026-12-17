// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Presentation/NOTICE.md in Core for source provenance.

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>
///     Where the Overview puts its facts and count cards, kept apart from the view so the rules can be checked without
///     a window: BMT's file card fills its columns top to bottom, and its record breakdown deals the cards that have
///     something to count round-robin into three columns.
/// </summary>
public static class OverviewLayout
{
    /// <summary>The number of columns of the facts card and of the card grid.</summary>
    public const int Columns = 3;

    /// <summary>
    ///     Splits items into columns top to bottom, then left to right, each column but the last as tall as the first,
    ///     as BMT's file card shows File and Size, then Format and Endianness, then Module and Compiled.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The items in reading order.</param>
    /// <param name="columns">The number of columns.</param>
    /// <returns>Exactly <paramref name="columns" /> lists; trailing ones are empty when the items run out.</returns>
    /// <exception cref="ArgumentNullException">The items are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The column count is less than one.</exception>
    public static IReadOnlyList<IReadOnlyList<T>> FillColumns<T>(IReadOnlyList<T> items, int columns)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        var height = (items.Count + columns - 1) / columns;
        var result = new IReadOnlyList<T>[columns];
        for (var column = 0; column < columns; column++)
        {
            var start = Math.Min(column * height, items.Count);
            var end = Math.Min(start + height, items.Count);
            result[column] = items.Skip(start).Take(end - start).ToArray();
        }

        return result;
    }

    /// <summary>The rows a card shows: those whose count is not zero, in the order given.</summary>
    /// <param name="group">The card.</param>
    /// <returns>The shown rows.</returns>
    /// <exception cref="ArgumentNullException">The card is null.</exception>
    public static IReadOnlyList<OverviewCount> ShownCounts(OverviewGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group.Counts.Where(count => count.Count != 0).ToArray();
    }

    /// <summary>Whether a card is shown: a card whose every count is zero would show only its title, so it is left out.</summary>
    /// <param name="group">The card.</param>
    /// <returns>True when at least one count is not zero.</returns>
    /// <exception cref="ArgumentNullException">The card is null.</exception>
    public static bool IsShown(OverviewGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group.Counts.Any(count => count.Count != 0);
    }

    /// <summary>
    ///     Deals the shown cards that do not span the columns round-robin, first card to the first column, so the
    ///     columns stay balanced however many cards are left out.
    /// </summary>
    /// <param name="groups">The cards in the order the application lists them.</param>
    /// <param name="columns">The number of columns.</param>
    /// <returns>Exactly <paramref name="columns" /> lists of cards, each top to bottom.</returns>
    /// <exception cref="ArgumentNullException">The cards are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The column count is less than one.</exception>
    public static IReadOnlyList<IReadOnlyList<OverviewGroup>> DealCards(IReadOnlyList<OverviewGroup> groups,
        int columns)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        var result = new List<OverviewGroup>[columns];
        for (var column = 0; column < columns; column++)
        {
            result[column] = [];
        }

        var dealt = 0;
        foreach (var group in groups)
        {
            if (group is null || group.SpansColumns || !IsShown(group))
            {
                continue;
            }

            result[dealt % columns].Add(group);
            dealt++;
        }

        return result.Select(static column => (IReadOnlyList<OverviewGroup>)column.ToArray()).ToArray();
    }

    /// <summary>The shown cards that span the columns, in the order given, for below the grid.</summary>
    /// <param name="groups">The cards in the order the application lists them.</param>
    /// <returns>The spanning cards that are shown.</returns>
    /// <exception cref="ArgumentNullException">The cards are null.</exception>
    public static IReadOnlyList<OverviewGroup> SpanningCards(IReadOnlyList<OverviewGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        return groups.Where(static group => group is not null && group.SpansColumns && IsShown(group)).ToArray();
    }
}
