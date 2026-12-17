// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Presentation/NOTICE.md in Core for source provenance.

namespace Slfx77.Multitool.Core.Presentation.DataTabs;

/// <summary>
///     Decides which Data tabs show and in what order, in the pattern of BethesdaMultitool's sub-tab policy: one display
///     order, a filter for the host the tabs sit in, and tabs that show only while the source offers something for them.
/// </summary>
/// <remarks>
///     <para>
///         The helpers are pure and chain. A typical application keeps every tab it can show, then narrows them for the
///         host and the loaded source:
///         <c>WithConditional(ForHost(Order(all, key, DataTabKeys.StandardOrder), key, host), key, Layouts, offered)</c>.
///         The generic forms work over the application's own tab type through a key selector, which is read once per tab;
///         the string forms work over the keys themselves.
///     </para>
///     <para>
///         Every helper refuses a tab whose key is not valid (<see cref="DataTabKeys.IsValidKey" />) or two tabs with the
///         same key, so a mistake in a tab set shows at once rather than as a missing or doubled tab.
///     </para>
/// </remarks>
public static class DataTabPolicy
{
    /// <summary>Puts keys in display order; keys the order does not list follow, in the order given.</summary>
    /// <param name="keys">The keys to show.</param>
    /// <param name="order">The display order, such as <see cref="DataTabKeys.StandardOrder" />.</param>
    /// <returns>A new list in display order.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A key is not valid or repeated.</exception>
    public static IReadOnlyList<string> Order(IEnumerable<string> keys, IReadOnlyList<string> order)
    {
        return Order(keys, static key => key, order);
    }

    /// <summary>
    ///     Puts tabs in display order: first those whose keys the order lists, in its order, then the rest in the order
    ///     given, as an application's own tabs follow the standard ones.
    /// </summary>
    /// <typeparam name="T">The application's tab type.</typeparam>
    /// <param name="tabs">The tabs to show.</param>
    /// <param name="keyOf">Reads a tab's key.</param>
    /// <param name="order">
    ///     The display order. An application that places its own key among the standard ones, as BMT puts Dialogue Views
    ///     after Dialogue, passes its own order.
    /// </param>
    /// <returns>A new list in display order.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A key is not valid or repeated.</exception>
    public static IReadOnlyList<T> Order<T>(IEnumerable<T> tabs, Func<T, string> keyOf, IReadOnlyList<string> order)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(keyOf);
        ArgumentNullException.ThrowIfNull(order);
        var entries = Read(tabs, keyOf);
        var rank = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < order.Count; index++)
        {
            if (order[index] is { } key)
            {
                rank.TryAdd(key, index);
            }
        }

        return entries
            .Select((entry, index) => (entry.Tab, Index: index,
                Rank: rank.TryGetValue(entry.Key, out var position) ? position : int.MaxValue))
            .OrderBy(entry => entry.Rank)
            .ThenBy(entry => entry.Index)
            .Select(entry => entry.Tab)
            .ToArray();
    }

    /// <summary>Keeps the keys a host shows, in the order given.</summary>
    /// <param name="keys">The keys in display order.</param>
    /// <param name="hostFilter">Whether the host shows a key.</param>
    /// <returns>A new list of the kept keys.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A key is not valid or repeated.</exception>
    public static IReadOnlyList<string> ForHost(IEnumerable<string> keys, Func<string, bool> hostFilter)
    {
        return ForHost(keys, static key => key, hostFilter);
    }

    /// <summary>
    ///     Keeps the tabs a host shows, in the order given, as BMT's Explore Data leaves out the dump-only Raw and
    ///     Coverage tabs and its Recovery document keeps only Overview, Raw, Coverage and Reports.
    /// </summary>
    /// <typeparam name="T">The application's tab type.</typeparam>
    /// <param name="tabs">The tabs in display order.</param>
    /// <param name="keyOf">Reads a tab's key.</param>
    /// <param name="hostFilter">Whether the host shows a key.</param>
    /// <returns>A new list of the kept tabs.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A key is not valid or repeated.</exception>
    public static IReadOnlyList<T> ForHost<T>(IEnumerable<T> tabs, Func<T, string> keyOf, Func<string, bool> hostFilter)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(keyOf);
        ArgumentNullException.ThrowIfNull(hostFilter);
        return Read(tabs, keyOf).Where(entry => hostFilter(entry.Key)).Select(entry => entry.Tab).ToArray();
    }

    /// <summary>Drops a conditional key while the source offers nothing for it; see the generic form.</summary>
    /// <param name="keys">The keys in display order.</param>
    /// <param name="key">The conditional key, such as <see cref="DataTabKeys.Layouts" />.</param>
    /// <param name="present">Whether the loaded source offers something for that tab.</param>
    /// <returns>The keys given when nothing is dropped, otherwise a new list without the key.</returns>
    /// <exception cref="ArgumentNullException">The keys are null.</exception>
    /// <exception cref="ArgumentException">A key is not valid or repeated.</exception>
    public static IReadOnlyList<string> WithConditional(IReadOnlyList<string> keys, string key, bool present)
    {
        return WithConditional(keys, static tab => tab, key, present);
    }

    /// <summary>
    ///     Drops a conditional tab while the source offers nothing for it, as BMT shows Layouts only for a source with
    ///     something to lay out. A present tab keeps its place, and an offer never adds a tab the list left out.
    /// </summary>
    /// <typeparam name="T">The application's tab type.</typeparam>
    /// <param name="tabs">The tabs in display order.</param>
    /// <param name="keyOf">Reads a tab's key.</param>
    /// <param name="key">The conditional key.</param>
    /// <param name="present">Whether the loaded source offers something for that tab.</param>
    /// <returns>The list given when nothing is dropped, otherwise a new list without the tab.</returns>
    /// <exception cref="ArgumentNullException">The tabs or the key selector are null.</exception>
    /// <exception cref="ArgumentException">A key is not valid or repeated.</exception>
    public static IReadOnlyList<T> WithConditional<T>(IReadOnlyList<T> tabs, Func<T, string> keyOf, string key,
        bool present)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentNullException.ThrowIfNull(keyOf);
        DataTabKeys.Validate(key, nameof(key));
        var entries = Read(tabs, keyOf);
        if (present || !entries.Any(entry => string.Equals(entry.Key, key, StringComparison.Ordinal)))
        {
            return tabs;
        }

        return entries.Where(entry => !string.Equals(entry.Key, key, StringComparison.Ordinal))
            .Select(entry => entry.Tab)
            .ToArray();
    }

    /// <summary>
    ///     The tab to select after the shown tabs change: the one selected before while it is still shown, else the
    ///     first, as BMT falls back to its first tab when a remembered selection no longer exists.
    /// </summary>
    /// <param name="previous">The key selected before, or null.</param>
    /// <param name="keys">The shown keys in display order.</param>
    /// <returns>The key to select, or null when no tab shows.</returns>
    /// <exception cref="ArgumentNullException">The keys are null.</exception>
    public static string? SelectionAfter(string? previous, IReadOnlyList<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (previous is not null && keys.Contains(previous, StringComparer.Ordinal))
        {
            return previous;
        }

        return keys.Count > 0 ? keys[0] : null;
    }

    /// <summary>Reads every tab's key once and refuses an invalid or repeated key.</summary>
    /// <typeparam name="T">The application's tab type.</typeparam>
    /// <param name="tabs">The tabs.</param>
    /// <param name="keyOf">Reads a tab's key.</param>
    /// <returns>Each tab with its key, in the order given.</returns>
    /// <exception cref="ArgumentException">A key is not valid or repeated.</exception>
    private static (T Tab, string Key)[] Read<T>(IEnumerable<T> tabs, Func<T, string> keyOf)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<(T Tab, string Key)>();
        foreach (var tab in tabs)
        {
            var key = keyOf(tab);
            DataTabKeys.Validate(key, nameof(tabs));
            if (!seen.Add(key))
            {
                throw new ArgumentException("Two Data tabs share the key '" + key + "'.", nameof(tabs));
            }

            entries.Add((tab, key));
        }

        return entries.ToArray();
    }
}
