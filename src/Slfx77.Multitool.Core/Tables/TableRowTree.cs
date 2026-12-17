// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     The rows a table knows: the roots and the children loaded so far, in source order, with each row's parent.
///     Every row object occurs once, so a row's parent, depth and check are unambiguous.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
internal sealed class TableRowTree<TRow> where TRow : class
{
    private readonly Dictionary<TRow, TRow[]> _children = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<TRow, TRow?> _parents = new(ReferenceEqualityComparer.Instance);
    private TRow[] _roots = [];

    /// <summary>The roots in source order; callers do not change the array.</summary>
    internal TRow[] Roots => _roots;

    /// <summary>The number of known rows: the roots and every loaded child.</summary>
    internal int Count => _parents.Count;

    /// <summary>Changes whenever the known rows change, so a check topology can tell it is out of date.</summary>
    internal long Version { get; private set; }

    /// <summary>Whether a row is known.</summary>
    /// <param name="row">Any row object.</param>
    internal bool Contains(TRow row) => _parents.ContainsKey(row);

    /// <summary>Whether a known row's children have loaded.</summary>
    /// <param name="row">Any row object.</param>
    internal bool IsLoaded(TRow row) => _children.ContainsKey(row);

    /// <summary>A row's parent, or null for a root or an unknown row.</summary>
    /// <param name="row">Any row object.</param>
    internal TRow? ParentOf(TRow row) => _parents.GetValueOrDefault(row);

    /// <summary>A row's loaded children in source order; empty before they load.</summary>
    /// <param name="row">Any row object.</param>
    internal IReadOnlyList<TRow> ChildrenOf(TRow row) =>
        _children.TryGetValue(row, out var children) ? children : Array.Empty<TRow>();

    /// <summary>The number of a row's ancestors.</summary>
    /// <param name="row">A known row.</param>
    internal int DepthOf(TRow row)
    {
        var depth = 0;
        for (var parent = ParentOf(row); parent is not null; parent = ParentOf(parent))
        {
            depth++;
        }

        return depth;
    }

    /// <summary>A copy of the known rows, for telling which rows a refresh dropped.</summary>
    internal HashSet<TRow> KnownRows() => new(_parents.Keys, ReferenceEqualityComparer.Instance);

    /// <summary>The known rows in source preorder: each row before its loaded children.</summary>
    internal List<TRow> Preorder()
    {
        var ordered = new List<TRow>(_parents.Count);
        var pending = new Stack<TRow>();
        for (var index = _roots.Length - 1; index >= 0; index--)
        {
            pending.Push(_roots[index]);
        }

        while (pending.TryPop(out var row))
        {
            ordered.Add(row);
            if (!_children.TryGetValue(row, out var children))
            {
                continue;
            }

            for (var index = children.Length - 1; index >= 0; index--)
            {
                pending.Push(children[index]);
            }
        }

        return ordered;
    }

    /// <summary>Replaces the roots and forgets every loaded child; nothing changes when the roots are rejected.</summary>
    /// <param name="roots">The new roots in source order.</param>
    /// <exception cref="ArgumentException">A root is null or occurs twice.</exception>
    internal void ReplaceRoots(IReadOnlyList<TRow> roots)
    {
        var copy = Distinct(roots, null, nameof(roots));
        _children.Clear();
        _parents.Clear();
        _roots = copy;
        foreach (var root in copy)
        {
            _parents.Add(root, null);
        }

        Version++;
    }

    /// <summary>Records a known row's children; nothing changes when they are rejected.</summary>
    /// <param name="parent">A known row whose children have not loaded.</param>
    /// <param name="children">The children in source order.</param>
    /// <exception cref="ArgumentException">
    ///     The parent is unknown or already loaded, or a child is null, occurs twice or is already in the tree.
    /// </exception>
    internal void SetChildren(TRow parent, IReadOnlyList<TRow> children)
    {
        if (!Contains(parent) || IsLoaded(parent))
        {
            throw new ArgumentException("Children load once for a known row.", nameof(parent));
        }

        var copy = Distinct(children, _parents, nameof(children));
        _children.Add(parent, copy);
        foreach (var child in copy)
        {
            _parents.Add(child, parent);
        }

        Version++;
    }

    /// <summary>Copies rows, rejecting a null row, a repeated row or a row already in the tree.</summary>
    /// <param name="rows">The supplied rows.</param>
    /// <param name="known">The rows already in the tree, or null when the tree is being replaced.</param>
    /// <param name="parameterName">The caller's parameter, for the exception.</param>
    /// <returns>The rows in their supplied order.</returns>
    private static TRow[] Distinct(IReadOnlyList<TRow> rows, Dictionary<TRow, TRow?>? known, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(rows, parameterName);
        var copy = new TRow[rows.Count];
        var seen = new HashSet<TRow>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < copy.Length; index++)
        {
            var row = rows[index];
            if (row is null || !seen.Add(row) || known?.ContainsKey(row) == true)
            {
                throw new ArgumentException("Each table row is a distinct object that occurs once.", parameterName);
            }

            copy[index] = row;
        }

        return copy;
    }
}
