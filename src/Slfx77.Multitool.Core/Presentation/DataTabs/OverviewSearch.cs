// SPDX-License-Identifier: 0BSD
using System.Text;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>Finds counts of an Overview by their text, and writes the whole Overview as text for the clipboard.</summary>
public static class OverviewSearch
{
    /// <summary>Keeps the counts that hold the text in their name, their number or their card's title.</summary>
    /// <param name="groups">The cards.</param>
    /// <param name="query">The text to find; empty keeps every count that isn't zero.</param>
    /// <param name="strings">The catalog the names are resolved with.</param>
    /// <param name="formatProvider">The format of the numbers, or null for the catalog's.</param>
    /// <returns>The cards that still hold a count, in their own order.</returns>
    public static IReadOnlyList<OverviewGroup> Filter(IReadOnlyList<OverviewGroup> groups, string? query, IStringCatalog strings,
        IFormatProvider? formatProvider = null)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(strings);
        string needle = query?.Trim() ?? string.Empty;
        return
        [
            .. groups.Where(group => group is not null).Select(group => group with
            {
                Counts = [.. OverviewLayout.ShownCounts(group).Where(count => Holds(group.Title.Resolve(strings)) || Holds(count.Label.Resolve(strings)) ||
                    Holds(Number(count.Count, strings, formatProvider)) || Holds(count.Count.ToString(strings.Culture)))]
            }).Where(group => group.Counts.Count > 0)
        ];

        bool Holds(string text) => text.Contains(needle, StringComparison.CurrentCultureIgnoreCase);
    }

    /// <summary>Writes every fact and count, a tab between a name and its value, so the text pastes into a spreadsheet.</summary>
    /// <param name="facts">The file's facts.</param>
    /// <param name="heading">The line over the cards, or null.</param>
    /// <param name="groups">The cards; counts of zero are left out, as on screen.</param>
    /// <param name="strings">The catalog the names are resolved with.</param>
    /// <param name="formatProvider">The format of the numbers, or null for the catalog's.</param>
    /// <returns>The text.</returns>
    public static string Summary(IReadOnlyList<OverviewFact> facts, DocumentText? heading, IReadOnlyList<OverviewGroup> groups, IStringCatalog strings,
        IFormatProvider? formatProvider = null)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(strings);
        var text = new StringBuilder();
        foreach (var fact in facts)
        {
            text.Append(fact.Label.Resolve(strings)).Append('\t').AppendLine(fact.Value);
        }
        if (heading is not null)
        {
            text.AppendLine().AppendLine(heading.Resolve(strings));
        }
        foreach (var group in Filter(groups, null, strings, formatProvider))
        {
            text.AppendLine().AppendLine(group.Title.Resolve(strings));
            foreach (var count in group.Counts)
            {
                text.Append(count.Label.Resolve(strings)).Append('\t').AppendLine(Number(count.Count, strings, formatProvider));
            }
        }
        return text.ToString().TrimEnd();
    }

    private static string Number(long count, IStringCatalog strings, IFormatProvider? formatProvider) => count.ToString("N0", formatProvider ?? strings.Culture);
}
