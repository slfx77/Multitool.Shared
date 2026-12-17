// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Searches a world catalog by entry label and detail, keeping the groups and parent entries of every match.</summary>
/// <remarks>
///     The query is split on white space. An entry matches when every term occurs, ignoring case, in its label or in its
///     detail (each term may match either), so "keep dungeon" finds an entry labeled "Keep" whose detail is
///     "DUNGEON_01". Case folding is ordinal and culture-invariant, so the result never depends on the display culture.
///     Group labels and identities are not searched. A blank query matches every entry. A match keeps its parent
///     entries and its group path visible, so a tree still reaches it; a match's own children stay hidden unless they
///     match. Visibility is computed once in O(entries x terms + groups); every query member afterwards is a lookup.
///     A blank query lists groups and entries in catalog order. A query lists the rows whose own name matches first,
///     then those that match only through their detail (<see cref="WorldCatalogSearchOrder" />): at every level of the
///     tree, and in <see cref="GetAllVisibleEntries" />, a group or entry takes the best rank it holds (exact name,
///     name prefix, every term in the name, detail), and the catalog order stands within each rank. Immutable and safe
///     for concurrent reads.
/// </remarks>
public sealed class WorldCatalogFilter
{
    private readonly Dictionary<string, int> _entryIndices;
    private readonly bool[] _entryMatches;
    private readonly bool[] _entryVisible;
    private readonly Dictionary<string, int> _groupIndices;
    private readonly bool[] _groupVisible;

    /// <summary>The ranked order of a query's lists, or null for a blank query (catalog order).</summary>
    private readonly WorldCatalogSearchOrder? _order;

    /// <summary>Evaluates a query against every entry of a catalog.</summary>
    /// <param name="catalog">The catalog to search.</param>
    /// <param name="query">The search text; null or blank shows the whole catalog.</param>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    public WorldCatalogFilter(WorldCatalog catalog, string? query)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        Catalog = catalog;
        Terms = ParseTerms(query);
        _entryIndices = new Dictionary<string, int>(catalog.Entries.Count, StringComparer.Ordinal);
        for (var index = 0; index < catalog.Entries.Count; index++)
        {
            _entryIndices.Add(catalog.Entries[index].Id, index);
        }

        _groupIndices = new Dictionary<string, int>(catalog.Groups.Count, StringComparer.Ordinal);
        for (var index = 0; index < catalog.Groups.Count; index++)
        {
            _groupIndices.Add(catalog.Groups[index].Id, index);
        }

        _entryMatches = new bool[catalog.Entries.Count];
        _entryVisible = new bool[catalog.Entries.Count];
        _groupVisible = new bool[catalog.Groups.Count];
        for (var index = 0; index < _entryMatches.Length; index++)
        {
            if (!IsMatch(catalog.Entries[index], Terms))
            {
                continue;
            }

            _entryMatches[index] = true;
            _entryVisible[index] = true;
            MatchCount++;
        }

        for (var index = 0; index < _entryMatches.Length; index++)
        {
            if (_entryMatches[index])
            {
                RevealAncestors(index);
            }
        }

        if (IsActive)
        {
            _order = new WorldCatalogSearchOrder(catalog, Terms, _entryMatches, _entryIndices, _groupIndices);
        }
    }

    /// <summary>Gets the searched catalog.</summary>
    public WorldCatalog Catalog { get; }

    /// <summary>Gets the search terms, in query order; empty for a blank query.</summary>
    public IReadOnlyList<string> Terms { get; }

    /// <summary>Gets whether the query narrows the catalog, that is, whether it has at least one term.</summary>
    public bool IsActive => Terms.Count > 0;

    /// <summary>Gets the number of entries that match the query; every entry when the query is blank.</summary>
    public int MatchCount { get; }

    /// <summary>Splits a query into its terms.</summary>
    /// <param name="query">The search text, or null.</param>
    /// <returns>The nonblank, trimmed terms in query order.</returns>
    public static IReadOnlyList<string> ParseTerms(string? query)
    {
        return string.IsNullOrWhiteSpace(query)
            ? Array.Empty<string>()
            : query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>Tests one entry against a set of terms.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="terms">The terms; an empty list matches every entry.</param>
    /// <returns>True when every term occurs, ignoring case, in the entry's label or detail.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static bool IsMatch(WorldEntry entry, IReadOnlyList<string> terms)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(terms);
        foreach (var term in terms)
        {
            if (!entry.Label.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                entry.Detail?.Contains(term, StringComparison.OrdinalIgnoreCase) != true)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Formats an entry for a catalog list: label, then detail in parentheses, then the content count.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="strings">The display catalog, whose culture formats the count.</param>
    /// <returns>
    ///     "Label (Detail), N" with the parts the entry has; the detail is omitted when it repeats the label. A blank label
    ///     falls back to the detail, then to the identity. An entry that offers no view is marked with its
    ///     <see cref="WorldEntry.UnavailableReason" />, or as having no map when it states none.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static string FormatEntryLabel(WorldEntry entry, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(strings);
        var detail = string.IsNullOrWhiteSpace(entry.Detail) ? null : entry.Detail;
        var name = !string.IsNullOrWhiteSpace(entry.Label) ? entry.Label : detail ?? entry.Id;
        if (string.Equals(name, detail, StringComparison.Ordinal))
        {
            detail = null;
        }

        var label = (detail, entry.ContentCount) switch
        {
            (null, null) => name,
            ({ } text, null) => strings.Format("World.Catalog.EntryDetail", name, text),
            (null, { } count) => strings.Format("World.Catalog.EntryCount", name, count),
            ({ } text, { } count) => strings.Format("World.Catalog.EntryDetailCount", name, text, count)
        };
        if (entry.Capabilities != WorldCapabilities.None)
        {
            return label;
        }

        return string.IsNullOrWhiteSpace(entry.UnavailableReason)
            ? strings.Format("World.Catalog.EntryUnavailable", label)
            : strings.Format("World.Catalog.EntryUnavailableReason", label, entry.UnavailableReason);
    }

    /// <summary>Formats a concise GUI caption from the authored name, optional count and availability.</summary>
    /// <param name="entry">The entry, whose identity replaces a blank name.</param>
    /// <param name="strings">The display catalog, whose culture formats the count.</param>
    /// <returns>The caption without source details or an expanded unavailability reason.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static string FormatEntryCaption(WorldEntry entry, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(strings);
        var name = GetEntryName(entry);
        var caption = entry.ContentCount is { } count
            ? strings.Format("World.Catalog.EntryCount", name, count)
            : name;
        return entry.Capabilities == WorldCapabilities.None
            ? strings.Format("World.Catalog.EntryUnavailable", caption)
            : caption;
    }

    /// <summary>Gets the name an entry's catalog row shows, for sentences that name the entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>
    ///     The nonblank label, else the identity: the name <see cref="FormatEntryCaption" /> shows, without its
    ///     count or unavailability marker.
    /// </returns>
    /// <remarks>
    ///     Source details are never used: they stay out of GUI text since the concise catalog captions (d35be2e1),
    ///     so a status line names an entry as the row the user chose does. <see cref="FormatEntryLabel" />, whose
    ///     blank label falls back to the detail, is a diagnostic label, not this name.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    public static string GetEntryName(WorldEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return string.IsNullOrWhiteSpace(entry.Label) ? entry.Id : entry.Label;
    }

    /// <summary>Chooses the status message for an entry that offers no view.</summary>
    /// <param name="entry">An entry whose <see cref="WorldEntry.Capabilities" /> are none.</param>
    /// <returns>
    ///     The resource key and its arguments: "World.NoViews" with the entry's name (<see cref="GetEntryName" />),
    ///     or "World.NoViewsReason" with the name and the entry's <see cref="WorldEntry.UnavailableReason" /> when it
    ///     states one (a blank reason counts as none, as in <see cref="FormatEntryLabel" />). The arguments are source
    ///     text, so a caller may keep them and format again after a language change.
    /// </returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    public static (string Key, object?[] Arguments) GetNoViewsMessage(WorldEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var name = GetEntryName(entry);
        if (string.IsNullOrWhiteSpace(entry.UnavailableReason))
        {
            return ("World.NoViews", [name]);
        }

        return ("World.NoViewsReason", [name, entry.UnavailableReason]);
    }

    /// <summary>Formats a group for a catalog list.</summary>
    /// <param name="group">The group.</param>
    /// <param name="strings">The display catalog resolving the group's resource key.</param>
    /// <returns>The localized resource, else the label, else the identity.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static string FormatGroupLabel(WorldCatalogGroup group, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(strings);
        if (group.LabelResourceKey is { } key)
        {
            return strings.GetString(key);
        }

        return string.IsNullOrWhiteSpace(group.Label) ? group.Id : group.Label;
    }

    /// <summary>Tests whether an entry of this catalog matches the query.</summary>
    /// <param name="entry">An entry; an entry of another catalog never matches.</param>
    /// <returns>True when the entry belongs to this catalog and matches.</returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    public bool Matches(WorldEntry entry)
    {
        return TryGetIndex(entry, out var index) && _entryMatches[index];
    }

    /// <summary>Tests whether an entry of this catalog is shown: it matches, or it is the parent of a shown entry.</summary>
    /// <param name="entry">An entry; an entry of another catalog is never shown.</param>
    /// <returns>True when the entry belongs to this catalog and is shown.</returns>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    public bool IsVisible(WorldEntry entry)
    {
        return TryGetIndex(entry, out var index) && _entryVisible[index];
    }

    /// <summary>Tests whether a group of this catalog is shown: it contains a shown entry, directly or nested.</summary>
    /// <param name="group">A group; a group of another catalog is never shown.</param>
    /// <returns>True when the group belongs to this catalog and is shown.</returns>
    /// <exception cref="ArgumentNullException">The group is null.</exception>
    public bool IsVisible(WorldCatalogGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return _groupIndices.TryGetValue(group.Id, out var index) && ReferenceEquals(Catalog.Groups[index], group) &&
               _groupVisible[index];
    }

    /// <summary>Gets the shown subgroups of a group, or the shown root groups, in the search order.</summary>
    /// <param name="groupId">A group identity of this catalog, or null for the root groups.</param>
    /// <returns>A new list of the shown groups: catalog order for a blank query, else ranked (see the remarks).</returns>
    /// <exception cref="ArgumentException">The group is not part of this catalog.</exception>
    public IReadOnlyList<WorldCatalogGroup> GetVisibleSubgroups(string? groupId)
    {
        var groups = groupId is null ? Catalog.RootGroups : Catalog.GetSubgroups(groupId);
        var visible = groups.Where(IsVisible);
        return _order is null ? visible.ToArray() : _order.Order(visible);
    }

    /// <summary>Gets the shown top-level entries of a group, in the search order.</summary>
    /// <param name="groupId">A group identity of this catalog.</param>
    /// <returns>
    ///     A new list of the shown entries that have no parent entry: catalog order for a blank query, else ranked (see
    ///     the remarks).
    /// </returns>
    /// <exception cref="ArgumentException">The group is not part of this catalog.</exception>
    public IReadOnlyList<WorldEntry> GetVisibleEntries(string groupId)
    {
        var visible = Catalog.GetEntries(groupId).Where(IsVisible);
        return _order is null ? visible.ToArray() : _order.Order(visible);
    }

    /// <summary>Gets the shown child entries of an entry, in the search order.</summary>
    /// <param name="entryId">An entry identity of this catalog.</param>
    /// <returns>A new list of the shown children: catalog order for a blank query, else ranked (see the remarks).</returns>
    /// <exception cref="ArgumentException">The entry is not part of this catalog.</exception>
    public IReadOnlyList<WorldEntry> GetVisibleChildren(string entryId)
    {
        var visible = Catalog.GetChildren(entryId).Where(IsVisible);
        return _order is null ? visible.ToArray() : _order.Order(visible);
    }

    /// <summary>Gets every shown entry of the catalog, at any depth, as one flat list in the search order.</summary>
    /// <returns>
    ///     A new list of the matches and the parent entries shown for them: catalog order for a blank query, else ranked
    ///     (see the remarks), a parent with the best rank below it.
    /// </returns>
    public IReadOnlyList<WorldEntry> GetAllVisibleEntries()
    {
        var visible = Catalog.Entries.Where((_, index) => _entryVisible[index]);
        return _order is null ? visible.ToArray() : _order.Order(visible);
    }

    /// <summary>Marks the parent entries and the group path of a matching entry as shown.</summary>
    /// <param name="index">The catalog index of the matching entry.</param>
    /// <remarks>
    ///     Walks stop at an ancestor that is already shown: either an earlier walk marked it together with all of its
    ///     ancestors, or it is a match whose own walk marks them.
    /// </remarks>
    private void RevealAncestors(int index)
    {
        var entry = Catalog.Entries[index];
        for (var parentId = entry.ParentId; parentId is not null;)
        {
            var parent = _entryIndices[parentId];
            if (_entryVisible[parent])
            {
                break;
            }

            _entryVisible[parent] = true;
            parentId = Catalog.Entries[parent].ParentId;
        }

        for (var groupId = entry.GroupId; groupId is not null;)
        {
            var group = _groupIndices[groupId];
            if (_groupVisible[group])
            {
                break;
            }

            _groupVisible[group] = true;
            groupId = Catalog.Groups[group].ParentId;
        }
    }

    /// <summary>Finds the catalog index of an entry object of this catalog.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="index">The index when found.</param>
    /// <returns>False for an entry of another catalog, even one with the same identity.</returns>
    private bool TryGetIndex(WorldEntry entry, out int index)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return _entryIndices.TryGetValue(entry.Id, out index) && ReferenceEquals(Catalog.Entries[index], entry);
    }
}
