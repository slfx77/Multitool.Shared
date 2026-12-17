// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     The order of a search's shown groups and entries: rows whose own name matches first, then rows that match only
///     through their detail, catalog order within each rank (<see cref="WorldCatalogMatchRank" />).
/// </summary>
/// <remarks>
///     A matching entry ranks by its own label against the query (<see cref="Rank" />). A shown item ranks as the best
///     match it holds: an entry as itself or its best matching descendant, a group as the best entry in it or in its
///     subgroups. So in a tree whose matches sit below groups and parent entries, the entry named exactly as the query
///     is on the first rows, ahead of parents that are shown only for a descendant matching through its detail (Arena's
///     "Random dungeon 1 of 14, 2 levels" ahead of the cities whose wilderness dungeons match it through their detail,
///     "... of grid chunk ... RANDOM1.MIF chunks"). Ranks are
///     computed once, in O(entries x terms) for the matches plus the ancestor walks, each of which stops at an ancestor
///     that already ranks at least as well. Immutable after construction and safe for concurrent reads.
/// </remarks>
internal sealed class WorldCatalogSearchOrder
{
    /// <summary>The order of an item no match is below; never asked for, as such an item is not shown.</summary>
    private const byte Unranked = byte.MaxValue;

    private readonly WorldCatalog _catalog;
    private readonly IReadOnlyDictionary<string, int> _entryIndices;
    private readonly byte[] _entryOrder;
    private readonly IReadOnlyDictionary<string, int> _groupIndices;
    private readonly byte[] _groupOrder;

    /// <summary>Ranks every match of a search and every group and parent entry above one.</summary>
    /// <param name="catalog">The searched catalog.</param>
    /// <param name="terms">The search terms, at least one (<see cref="WorldCatalogFilter.ParseTerms" />).</param>
    /// <param name="matches">Per catalog entry, whether it matches the terms.</param>
    /// <param name="entryIndices">The catalog index of every entry identity.</param>
    /// <param name="groupIndices">The catalog index of every group identity.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">There is no term, or the matches do not cover the catalog's entries.</exception>
    internal WorldCatalogSearchOrder(WorldCatalog catalog, IReadOnlyList<string> terms, IReadOnlyList<bool> matches,
        IReadOnlyDictionary<string, int> entryIndices, IReadOnlyDictionary<string, int> groupIndices)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(entryIndices);
        ArgumentNullException.ThrowIfNull(groupIndices);
        if (terms.Count == 0)
        {
            throw new ArgumentException("A search order needs at least one term.", nameof(terms));
        }

        if (matches.Count != catalog.Entries.Count)
        {
            throw new ArgumentException("The matches must cover every catalog entry.", nameof(matches));
        }

        _catalog = catalog;
        _entryIndices = entryIndices;
        _groupIndices = groupIndices;
        _entryOrder = new byte[catalog.Entries.Count];
        _groupOrder = new byte[catalog.Groups.Count];
        Array.Fill(_entryOrder, Unranked);
        Array.Fill(_groupOrder, Unranked);
        var phrase = Phrase(terms);
        for (var index = 0; index < matches.Count; index++)
        {
            if (matches[index])
            {
                Lower(index, (byte)Rank(catalog.Entries[index], terms, phrase));
            }
        }
    }

    /// <summary>The query as the ranks compare it: its terms joined by single spaces.</summary>
    /// <param name="terms">The search terms.</param>
    /// <returns>The phrase.</returns>
    /// <exception cref="ArgumentNullException">The terms are null.</exception>
    internal static string Phrase(IReadOnlyList<string> terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        return string.Join(' ', terms);
    }

    /// <summary>Ranks an entry that matches the terms by how its own label answers the query.</summary>
    /// <param name="entry">An entry that matches the terms (<see cref="WorldCatalogFilter.IsMatch" />).</param>
    /// <param name="terms">The search terms.</param>
    /// <param name="phrase">The terms joined by single spaces (<see cref="Phrase" />).</param>
    /// <returns>
    ///     <see cref="WorldCatalogMatchRank.ExactName" /> when the trimmed label is the phrase,
    ///     <see cref="WorldCatalogMatchRank.NamePrefix" /> when it starts with the phrase,
    ///     <see cref="WorldCatalogMatchRank.NameContains" /> when every term occurs in it, else
    ///     <see cref="WorldCatalogMatchRank.Detail" />; every comparison ordinal and ignoring case, as the filter's.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    internal static WorldCatalogMatchRank Rank(WorldEntry entry, IReadOnlyList<string> terms, string phrase)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentNullException.ThrowIfNull(phrase);
        var label = entry.Label.Trim();
        if (string.Equals(label, phrase, StringComparison.OrdinalIgnoreCase))
        {
            return WorldCatalogMatchRank.ExactName;
        }

        if (label.StartsWith(phrase, StringComparison.OrdinalIgnoreCase))
        {
            return WorldCatalogMatchRank.NamePrefix;
        }

        foreach (var term in terms)
        {
            if (!label.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return WorldCatalogMatchRank.Detail;
            }
        }

        return WorldCatalogMatchRank.NameContains;
    }

    /// <summary>Orders shown entries of this catalog by the best rank each holds, keeping their order within a rank.</summary>
    /// <param name="entries">Shown entries of this catalog, in catalog order.</param>
    /// <returns>A new array.</returns>
    /// <exception cref="ArgumentNullException">The entries are null.</exception>
    internal WorldEntry[] Order(IEnumerable<WorldEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return [.. entries.OrderBy(entry => _entryOrder[_entryIndices[entry.Id]])];
    }

    /// <summary>Orders shown groups of this catalog by the best rank each holds, keeping their order within a rank.</summary>
    /// <param name="groups">Shown groups of this catalog, in catalog order.</param>
    /// <returns>A new array.</returns>
    /// <exception cref="ArgumentNullException">The groups are null.</exception>
    internal WorldCatalogGroup[] Order(IEnumerable<WorldCatalogGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        return [.. groups.OrderBy(group => _groupOrder[_groupIndices[group.Id]])];
    }

    /// <summary>Lowers a match's order, and its parent entries' and group path's, to its rank where it is better.</summary>
    /// <param name="index">The catalog index of the matching entry.</param>
    /// <param name="rank">Its rank.</param>
    /// <remarks>
    ///     Every lowered item has every ancestor lowered as far, and a child entry shares its parent's group, so a walk
    ///     stops at the first item that already ranks at least as well: everything above it does too.
    /// </remarks>
    private void Lower(int index, byte rank)
    {
        var current = index;
        while (true)
        {
            if (_entryOrder[current] <= rank)
            {
                return;
            }

            _entryOrder[current] = rank;
            if (_catalog.Entries[current].ParentId is not { } parentId)
            {
                break;
            }

            current = _entryIndices[parentId];
        }

        for (var groupId = _catalog.Entries[index].GroupId; groupId is not null;)
        {
            var group = _groupIndices[groupId];
            if (_groupOrder[group] <= rank)
            {
                return;
            }

            _groupOrder[group] = rank;
            groupId = _catalog.Groups[group].ParentId;
        }
    }
}
