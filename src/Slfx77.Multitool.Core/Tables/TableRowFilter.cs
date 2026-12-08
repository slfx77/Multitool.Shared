// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     A table's search, type and predicate filters over its ordered rows, through the Shared
///     <see cref="BrowserFilterController{TItem}" /> hierarchy rules: the ancestors of a match stay as its context, a
///     matching parent brings its eligible descendants, and only rows under expanded ancestors are shown.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     A row whose type is null or blank is a structure row, such as a folder. As in BMT's asset tree, the type filter
///     shows a structure row only when some row below it has a chosen type; one whose children have not loaded yet
///     stays, because what it holds is not known. The type filter applies only while some, but not all, of its types are
///     chosen.
/// </remarks>
internal sealed class TableRowFilter<TRow> : IDisposable where TRow : class
{
    private readonly Action _changed;
    private readonly BrowserFilterController<TRow> _controller;
    private readonly Dictionary<TRow, bool> _structures = new(ReferenceEqualityComparer.Instance);
    private readonly TableRowTree<TRow> _tree;
    private Predicate<TRow>? _combined;
    private bool _dirty = true;
    private bool _disposed;
    private Predicate<TRow>? _predicate;
    private TRow[]? _roots;
    private Func<TRow, string?>? _typeIdOf;
    private BrowserTypeFilterSelection? _types;

    /// <summary>Creates the filters with an empty search and no type or predicate filter.</summary>
    /// <param name="tree">The known rows, read for the loaded rows below a structure row.</param>
    /// <param name="searchFields">A row's searchable texts.</param>
    /// <param name="children">A row's loaded children in display order.</param>
    /// <param name="isExpanded">Whether a row's children are shown.</param>
    /// <param name="changed">Called when the type selection changed.</param>
    internal TableRowFilter(TableRowTree<TRow> tree, Func<TRow, IEnumerable<string?>> searchFields,
        Func<TRow, IReadOnlyList<TRow>> children, Predicate<TRow> isExpanded, Action changed)
    {
        _tree = tree;
        _controller = new BrowserFilterController<TRow>(searchFields, children, isExpanded);
        _changed = changed;
    }

    /// <summary>The search text.</summary>
    internal string Query { get; private set; } = string.Empty;

    /// <summary>
    ///     Whether a filter narrows the rows: a search text that is not blank, the application's predicate, or a type
    ///     selection that leaves a type out.
    /// </summary>
    internal bool IsActive => !string.IsNullOrWhiteSpace(Query) || _predicate is not null || ActiveTypes is not null;

    /// <summary>The type selection while it leaves some type out, or null while the type filter passes every row.</summary>
    private BrowserTypeFilterSelection? ActiveTypes =>
        _types is { Options.Count: > 0 } types && types.AllSelected != true && _typeIdOf is not null ? types : null;

    /// <summary>Sets the search text, matched as an ordinal case-insensitive substring of any search field.</summary>
    /// <param name="query">The search text; white space alone shows every row.</param>
    /// <returns>Whether the text changed.</returns>
    internal bool SetSearch(string query)
    {
        if (StringComparer.Ordinal.Equals(Query, query))
        {
            return false;
        }

        Query = query;
        _dirty = true;
        return true;
    }

    /// <summary>Sets the application's own row filter.</summary>
    /// <param name="predicate">Whether a row is eligible, or null for every row.</param>
    internal void SetPredicate(Predicate<TRow>? predicate)
    {
        _predicate = predicate;
        Combine();
    }

    /// <summary>Follows a type selection, or stops following one.</summary>
    /// <param name="types">The type selection, or null for no type filter.</param>
    /// <param name="typeIdOf">A row's type identity, or null when <paramref name="types" /> is null.</param>
    internal void SetTypeFilter(BrowserTypeFilterSelection? types, Func<TRow, string?>? typeIdOf)
    {
        if (_types is not null)
        {
            _types.Changed -= Types_Changed;
        }

        _types = types;
        _typeIdOf = typeIdOf;
        if (types is not null)
        {
            types.Changed += Types_Changed;
        }

        Combine();
    }

    /// <summary>The rows to show, in display order, for the given ordered roots.</summary>
    /// <param name="roots">The roots in display order; a new array means the roots or their order changed.</param>
    /// <returns>The shown rows: the controller's live collection, valid until the next evaluation.</returns>
    internal ReadOnlyObservableCollection<TRow> Evaluate(TRow[] roots)
    {
        // Loaded children may have changed since the last evaluation, so structure rows are decided again.
        _structures.Clear();
        var rootsChanged = !ReferenceEquals(roots, _roots);
        if (rootsChanged)
        {
            _controller.ReplaceItems(roots);
            _roots = roots;
        }

        if (_dirty || !rootsChanged)
        {
            // Expansion and loaded children are read live, so evaluating again shows their changes.
            _controller.SetFilter(Query, _combined);
        }

        _dirty = false;
        return _controller.VisibleItems;
    }

    /// <summary>Stops following the type selection and releases the controller.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_types is not null)
        {
            _types.Changed -= Types_Changed;
            _types = null;
        }

        _controller.Dispose();
    }

    /// <summary>Builds the one predicate the controller evaluates, or none when no filter applies.</summary>
    private void Combine()
    {
        if (_predicate is null && _types is null)
        {
            _combined = null;
        }
        else
        {
            _combined = Passes;
        }

        _dirty = true;
    }

    /// <summary>Whether a row passes the type filter and the application's predicate.</summary>
    /// <param name="row">A row.</param>
    private bool Passes(TRow row)
    {
        return TypePasses(row) && (_predicate is null || _predicate(row));
    }

    /// <summary>Whether a row's type is chosen, or a structure row holds such a row; an inactive filter passes all.</summary>
    /// <param name="row">A row.</param>
    private bool TypePasses(TRow row)
    {
        if (ActiveTypes is not { } types || _typeIdOf is not { } typeIdOf)
        {
            return true;
        }

        var id = typeIdOf(row);
        return string.IsNullOrWhiteSpace(id) ? StructurePasses(row, types, typeIdOf) : types.IsSelected(id);
    }

    /// <summary>
    ///     Whether a structure row stays under the type filter: its children have not loaded, or a loaded row below it
    ///     has a chosen type. Each structure row is decided once per evaluation, after the structure rows below it.
    /// </summary>
    /// <param name="row">A structure row.</param>
    /// <param name="types">The active type selection.</param>
    /// <param name="typeIdOf">A row's type identity.</param>
    private bool StructurePasses(TRow row, BrowserTypeFilterSelection types, Func<TRow, string?> typeIdOf)
    {
        if (_structures.TryGetValue(row, out var decided))
        {
            return decided;
        }

        var pending = new Stack<(TRow Row, bool Children)>();
        pending.Push((row, false));
        while (pending.TryPop(out var frame))
        {
            if (!_tree.IsLoaded(frame.Row))
            {
                _structures[frame.Row] = true;
                continue;
            }

            var children = _tree.ChildrenOf(frame.Row);
            if (!frame.Children)
            {
                // Decide the structure rows below first; this row is decided when its frame returns.
                pending.Push((frame.Row, true));
                foreach (var child in children)
                {
                    if (string.IsNullOrWhiteSpace(typeIdOf(child)) && !_structures.ContainsKey(child))
                    {
                        pending.Push((child, false));
                    }
                }

                continue;
            }

            var shown = false;
            foreach (var child in children)
            {
                var id = typeIdOf(child);
                if (string.IsNullOrWhiteSpace(id) ? _structures[child] : types.IsSelected(id))
                {
                    shown = true;
                    break;
                }
            }

            _structures[frame.Row] = shown;
        }

        return _structures[row];
    }

    /// <summary>Evaluates again after the type selection changed.</summary>
    /// <param name="sender">The type selection.</param>
    /// <param name="args">Unused.</param>
    private void Types_Changed(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _dirty = true;
        _changed();
    }
}
