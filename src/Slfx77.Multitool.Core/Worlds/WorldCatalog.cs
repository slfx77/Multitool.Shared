// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>An immutable, validated list of the worlds one source generation can show, organized into groups.</summary>
/// <remarks>
///     Groups and entries are flat ordered lists linked by identity: a group names its parent group, an entry names
///     its group and optionally a parent entry (levels under a dungeon, child worlds under a parent world). Construction
///     rejects repeated identities, unresolved or cyclic parents, parent entries in another group, nesting deeper than
///     <see cref="WorldLimits.MaximumDepth" />, and entries stamped with another source generation. Navigation lists
///     are built once in O(groups + entries) and keep catalog order, which is the adapter's display order.
/// </remarks>
public sealed class WorldCatalog
{
    private readonly IReadOnlyList<WorldEntry>[] _children;
    private readonly int[] _entryGroups;
    private readonly FrozenDictionary<string, int> _entryIndices;
    private readonly IReadOnlyList<WorldEntry>[] _groupEntries;
    private readonly FrozenDictionary<string, int> _groupIndices;
    private readonly int[] _groupParents;
    private readonly IReadOnlyList<WorldCatalogGroup>[] _subgroups;

    /// <summary>Copies and validates groups and entries published by one source generation.</summary>
    /// <param name="sourceGeneration">The nonnegative source generation every entry must carry.</param>
    /// <param name="groups">Ordered group descriptors; parents may appear before or after their children.</param>
    /// <param name="entries">Ordered entries; parents may appear before or after their children.</param>
    /// <exception cref="ArgumentNullException">A collection is null.</exception>
    /// <exception cref="ArgumentException">
    ///     A collection holds null, an identity repeats, a parent or group is unresolved, a parent entry belongs to
    ///     another group, the parents form a cycle, or an entry carries another source generation.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The generation is negative, a count exceeds its limit, or nesting exceeds the depth limit.
    /// </exception>
    public WorldCatalog(long sourceGeneration, IReadOnlyList<WorldCatalogGroup> groups,
        IReadOnlyList<WorldEntry> entries)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceGeneration);
        Groups = MapValidation.Copy(groups, WorldLimits.MaximumGroups, nameof(groups));
        Entries = MapValidation.Copy(entries, WorldLimits.MaximumEntries, nameof(entries));
        _groupIndices = IndexIdentities(Groups, static group => group.Id, nameof(groups),
            "World catalog group identities must be unique.");
        _entryIndices = IndexIdentities(Entries, static entry => entry.Id, nameof(entries),
            "World catalog entry identities must be unique.");
        _groupParents = new int[Groups.Count];
        for (var index = 0; index < Groups.Count; index++)
        {
            _groupParents[index] = Resolve(_groupIndices, Groups[index].ParentId, nameof(groups),
                "A world catalog group names a parent group that is not in the catalog.");
        }

        RequireAcyclic(_groupParents, nameof(groups));
        var entryParents = new int[Entries.Count];
        _entryGroups = new int[Entries.Count];
        for (var index = 0; index < Entries.Count; index++)
        {
            var entry = Entries[index];
            if (entry.SourceGeneration != sourceGeneration)
            {
                throw new ArgumentException("A world catalog entry belongs to another source generation.",
                    nameof(entries));
            }

            _entryGroups[index] = Resolve(_groupIndices, entry.GroupId, nameof(entries),
                "A world catalog entry names a group that is not in the catalog.");
            entryParents[index] = Resolve(_entryIndices, entry.ParentId, nameof(entries),
                "A world catalog entry names a parent entry that is not in the catalog.");
        }

        for (var index = 0; index < Entries.Count; index++)
        {
            if (entryParents[index] >= 0 && _entryGroups[entryParents[index]] != _entryGroups[index])
            {
                throw new ArgumentException("A child world catalog entry must belong to its parent's group.",
                    nameof(entries));
            }
        }

        RequireAcyclic(entryParents, nameof(entries));
        SourceGeneration = sourceGeneration;
        _subgroups = Bucket(Groups, Groups.Count, index => _groupParents[index], out var rootGroups);
        RootGroups = rootGroups;
        _children = Bucket(Entries, Entries.Count, index => entryParents[index], out _);
        _groupEntries = Bucket(Entries, Groups.Count,
            index => entryParents[index] < 0 ? _entryGroups[index] : -1, out _);
    }

    /// <summary>Gets the source generation that published every entry.</summary>
    public long SourceGeneration { get; }

    /// <summary>Gets every copied group in catalog order.</summary>
    public IReadOnlyList<WorldCatalogGroup> Groups { get; }

    /// <summary>Gets every copied entry in catalog order, including nested entries.</summary>
    public IReadOnlyList<WorldEntry> Entries { get; }

    /// <summary>Gets the groups without a parent, in catalog order.</summary>
    public IReadOnlyList<WorldCatalogGroup> RootGroups { get; }

    /// <summary>Finds a group by its exact ordinal identity.</summary>
    /// <param name="id">The group identity.</param>
    /// <param name="group">The group when found; otherwise null.</param>
    /// <returns>True when this catalog contains the group.</returns>
    public bool TryGetGroup(string id, [NotNullWhen(true)] out WorldCatalogGroup? group)
    {
        ArgumentNullException.ThrowIfNull(id);
        group = _groupIndices.TryGetValue(id, out var index) ? Groups[index] : null;
        return group is not null;
    }

    /// <summary>Finds an entry by its exact ordinal identity.</summary>
    /// <param name="id">The entry identity.</param>
    /// <param name="entry">The entry when found; otherwise null.</param>
    /// <returns>True when this catalog contains the entry.</returns>
    public bool TryGetEntry(string id, [NotNullWhen(true)] out WorldEntry? entry)
    {
        ArgumentNullException.ThrowIfNull(id);
        entry = _entryIndices.TryGetValue(id, out var index) ? Entries[index] : null;
        return entry is not null;
    }

    /// <summary>Gets the direct child groups of a group, in catalog order.</summary>
    /// <param name="groupId">A group identity from this catalog.</param>
    /// <returns>The child groups; empty for a leaf group.</returns>
    /// <exception cref="ArgumentException">The group is not part of this catalog.</exception>
    public IReadOnlyList<WorldCatalogGroup> GetSubgroups(string groupId)
    {
        return _subgroups[GroupIndex(groupId)];
    }

    /// <summary>Gets the entries directly in a group that have no parent entry, in catalog order.</summary>
    /// <param name="groupId">A group identity from this catalog.</param>
    /// <returns>The top-level entries of the group; nested entries are reached through <see cref="GetChildren" />.</returns>
    /// <exception cref="ArgumentException">The group is not part of this catalog.</exception>
    public IReadOnlyList<WorldEntry> GetEntries(string groupId)
    {
        return _groupEntries[GroupIndex(groupId)];
    }

    /// <summary>Gets the direct child entries of an entry, such as the levels of a dungeon, in catalog order.</summary>
    /// <param name="entryId">An entry identity from this catalog.</param>
    /// <returns>The child entries; empty for a leaf entry.</returns>
    /// <exception cref="ArgumentException">The entry is not part of this catalog.</exception>
    public IReadOnlyList<WorldEntry> GetChildren(string entryId)
    {
        return _children[EntryIndex(entryId)];
    }

    /// <summary>Gets the group path of an entry, from its root group down to the group that contains it.</summary>
    /// <param name="entryId">An entry identity from this catalog.</param>
    /// <returns>A new list of groups, root first; never empty.</returns>
    /// <exception cref="ArgumentException">The entry is not part of this catalog.</exception>
    public IReadOnlyList<WorldCatalogGroup> GetGroupPath(string entryId)
    {
        var path = new List<WorldCatalogGroup>();
        for (var group = _entryGroups[EntryIndex(entryId)]; group >= 0; group = _groupParents[group])
        {
            path.Add(Groups[group]);
        }

        path.Reverse();
        return path.AsReadOnly();
    }

    /// <summary>Resolves a group identity or rejects one from another catalog.</summary>
    /// <param name="groupId">The requested group identity.</param>
    /// <returns>The group's catalog ordinal.</returns>
    private int GroupIndex(string groupId)
    {
        ArgumentNullException.ThrowIfNull(groupId);
        return _groupIndices.TryGetValue(groupId, out var index)
            ? index
            : throw new ArgumentException("The group is not part of this world catalog.", nameof(groupId));
    }

    /// <summary>Resolves an entry identity or rejects one from another catalog.</summary>
    /// <param name="entryId">The requested entry identity.</param>
    /// <returns>The entry's catalog ordinal.</returns>
    private int EntryIndex(string entryId)
    {
        ArgumentNullException.ThrowIfNull(entryId);
        return _entryIndices.TryGetValue(entryId, out var index)
            ? index
            : throw new ArgumentException("The entry is not part of this world catalog.", nameof(entryId));
    }

    /// <summary>Maps unique identities to ordinals, rejecting a repeated identity.</summary>
    /// <param name="items">The copied items.</param>
    /// <param name="identity">Selects each item's identity.</param>
    /// <param name="parameter">The public argument name.</param>
    /// <param name="message">The duplicate-identity message.</param>
    /// <returns>An ordinal-comparing lookup.</returns>
    private static FrozenDictionary<string, int> IndexIdentities<T>(IReadOnlyList<T> items, Func<T, string> identity,
        string parameter, string message)
    {
        var indices = new Dictionary<string, int>(items.Count, StringComparer.Ordinal);
        for (var index = 0; index < items.Count; index++)
        {
            if (!indices.TryAdd(identity(items[index]), index))
            {
                throw new ArgumentException(message, parameter);
            }
        }

        return indices.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Resolves an optional parent identity to an ordinal, or minus one for none.</summary>
    /// <param name="indices">The identity lookup.</param>
    /// <param name="id">The optional identity.</param>
    /// <param name="parameter">The public argument name.</param>
    /// <param name="message">The unresolved-identity message.</param>
    /// <returns>The ordinal, or minus one when the identity is null.</returns>
    private static int Resolve(FrozenDictionary<string, int> indices, string? id, string parameter, string message)
    {
        if (id is null)
        {
            return -1;
        }

        return indices.TryGetValue(id, out var index) ? index : throw new ArgumentException(message, parameter);
    }

    /// <summary>Walks every parent chain once, rejecting cycles and nesting beyond the depth limit.</summary>
    /// <param name="parents">Parent ordinals, minus one for a root.</param>
    /// <param name="parameter">The public argument name.</param>
    /// <remarks>Each node's depth is memoized, so the walk is O(n) however the chains are ordered.</remarks>
    private static void RequireAcyclic(int[] parents, string parameter)
    {
        // Zero means unvisited, minus one means on the chain being walked, a positive value is depth (root = 1).
        var depths = new int[parents.Length];
        var chain = new List<int>();
        for (var start = 0; start < parents.Length; start++)
        {
            chain.Clear();
            var current = start;
            while (current >= 0 && depths[current] == 0)
            {
                depths[current] = -1;
                chain.Add(current);
                current = parents[current];
            }

            if (current >= 0 && depths[current] < 0)
            {
                throw new ArgumentException("World catalog parents must not form a cycle.", parameter);
            }

            var depth = current < 0 ? 0 : depths[current];
            for (var index = chain.Count - 1; index >= 0; index--)
            {
                if (++depth > WorldLimits.MaximumDepth)
                {
                    throw new ArgumentOutOfRangeException(parameter, "World catalog nesting exceeds the depth limit.");
                }

                depths[chain[index]] = depth;
            }
        }
    }

    /// <summary>Distributes items into per-owner ordered lists; items with a negative owner are roots.</summary>
    /// <param name="items">The copied items in catalog order.</param>
    /// <param name="owners">The number of owner slots.</param>
    /// <param name="owner">Selects an item's owner ordinal, or a negative value for a root.</param>
    /// <param name="roots">The items without an owner, in catalog order.</param>
    /// <returns>One read-only list per owner, in catalog order.</returns>
    private static IReadOnlyList<T>[] Bucket<T>(IReadOnlyList<T> items, int owners, Func<int, int> owner,
        out IReadOnlyList<T> roots)
    {
        var lists = new List<T>?[owners];
        var rootList = new List<T>();
        for (var index = 0; index < items.Count; index++)
        {
            var slot = owner(index);
            if (slot < 0)
            {
                rootList.Add(items[index]);
            }
            else
            {
                (lists[slot] ??= []).Add(items[index]);
            }
        }

        roots = rootList.AsReadOnly();
        var result = new IReadOnlyList<T>[owners];
        for (var index = 0; index < owners; index++)
        {
            result[index] = lists[index] is { } list ? list.AsReadOnly() : Array.Empty<T>();
        }

        return result;
    }
}
