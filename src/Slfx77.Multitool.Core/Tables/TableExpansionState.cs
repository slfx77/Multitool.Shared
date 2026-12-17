// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     Which rows are expanded, and the lazy loading of their children: each row's children load once per refresh,
///     however often the row is expanded, collapsed or asked for while its load runs.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
/// <remarks>
///     Use on the presentation thread. A load resumes on the context it started on. A refresh starts a new generation:
///     loads of the previous one are cancelled and their results, or failures, are discarded.
/// </remarks>
internal sealed class TableExpansionState<TRow> : IDisposable where TRow : class
{
    private readonly Action _changed;
    private readonly HashSet<TRow> _expanded = new(ReferenceEqualityComparer.Instance);
    private readonly Action<TRow, Exception> _failed;
    private readonly Dictionary<TRow, Task> _loads = new(ReferenceEqualityComparer.Instance);
    private readonly ITableRows<TRow> _rows;
    private readonly TableRowTree<TRow> _tree;
    private CancellationTokenSource _cancellation = new();
    private bool _disposed;
    private long _generation;

    /// <summary>Tracks expansion for a tree whose children the rows adapter loads.</summary>
    /// <param name="rows">The application's rows.</param>
    /// <param name="tree">The known rows, which receives loaded children.</param>
    /// <param name="changed">Called after an expansion or a load changed what the table shows.</param>
    /// <param name="failed">Called after a load failed and its row collapsed.</param>
    internal TableExpansionState(ITableRows<TRow> rows, TableRowTree<TRow> tree, Action changed,
        Action<TRow, Exception> failed)
    {
        _rows = rows;
        _tree = tree;
        _changed = changed;
        _failed = failed;
    }

    /// <summary>Whether the state was disposed, after which nothing loads.</summary>
    internal bool IsDisposed => _disposed;

    /// <summary>Whether a row is expanded.</summary>
    /// <param name="row">Any row object.</param>
    internal bool IsExpanded(TRow row) => _expanded.Contains(row);

    /// <summary>Whether a row's children are loading.</summary>
    /// <param name="row">Any row object.</param>
    internal bool IsLoading(TRow row) => _loads.TryGetValue(row, out var load) && !load.IsCompleted;

    /// <summary>Marks a row expanded.</summary>
    /// <param name="row">A known row.</param>
    /// <returns>Whether it was collapsed before.</returns>
    internal bool Expand(TRow row) => _expanded.Add(row);

    /// <summary>Marks a row collapsed; a load in progress still completes and keeps its children.</summary>
    /// <param name="row">Any row object.</param>
    /// <returns>Whether it was expanded before.</returns>
    internal bool Collapse(TRow row) => _expanded.Remove(row);

    /// <summary>Collapses every row; loaded children are kept, so expanding again loads nothing.</summary>
    internal void CollapseAll() => _expanded.Clear();

    /// <summary>
    ///     Starts a new generation for a refresh: loads in progress are cancelled, and rows that were not known before
    ///     the refresh are forgotten. Rows known before stay expanded, so they expand again once their parents reload.
    /// </summary>
    /// <param name="previouslyKnown">The rows the tree knew before the refresh.</param>
    internal void Restart(HashSet<TRow> previouslyKnown)
    {
        _expanded.IntersectWith(previouslyKnown);
        _generation++;
        _loads.Clear();
        var previous = _cancellation;
        _cancellation = new CancellationTokenSource();
        previous.Cancel();
        previous.Dispose();
    }

    /// <summary>The row's load in progress, or a new one; a completed task when its children are known.</summary>
    /// <param name="row">A known row.</param>
    /// <returns>Completion of the load; a failed load collapses the row and is reported rather than thrown.</returns>
    internal Task EnsureLoad(TRow row)
    {
        if (_loads.TryGetValue(row, out var pending))
        {
            if (!pending.IsCompleted)
            {
                return pending;
            }

            _loads.Remove(row);
        }

        if (_disposed || _tree.IsLoaded(row))
        {
            return Task.CompletedTask;
        }

        var load = LoadAsync(row, _generation, _cancellation.Token);
        if (!load.IsCompleted)
        {
            _loads[row] = load;
        }

        return load;
    }

    /// <summary>Starts the loads of a loaded row's children that are still marked expanded, so nested expansion returns.</summary>
    /// <param name="row">A row whose children have loaded.</param>
    internal void ResumeChildren(TRow row)
    {
        foreach (var child in _tree.ChildrenOf(row))
        {
            if (_expanded.Contains(child) && !_tree.IsLoaded(child) && _rows.CanExpand(child))
            {
                _ = EnsureLoad(child);
            }
        }
    }

    /// <summary>Cancels every load; their results are discarded.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _loads.Clear();
        _cancellation.Cancel();
        _cancellation.Dispose();
    }

    /// <summary>Loads one row's children and records them, unless the generation has moved on.</summary>
    /// <param name="row">The row.</param>
    /// <param name="generation">The generation the load belongs to.</param>
    /// <param name="cancellationToken">Cancelled when the generation ends.</param>
    /// <returns>Completion; a failed load is reported, not thrown.</returns>
    private async Task LoadAsync(TRow row, long generation, CancellationToken cancellationToken)
    {
        try
        {
            var children = await _rows.ChildrenAsync(row, cancellationToken);
            if (!IsCurrent(generation))
            {
                return;
            }

            _loads.Remove(row);
            _tree.SetChildren(row, children);
        }
        catch (Exception) when (!IsCurrent(generation))
        {
            // A load nobody waits for any more is not reported.
            return;
        }
        catch (Exception error)
        {
            _loads.Remove(row);
            _expanded.Remove(row);
            _changed();
            _failed(row, error);
            return;
        }

        ResumeChildren(row);
        _changed();
    }

    /// <summary>Whether a load still belongs to the current generation.</summary>
    /// <param name="generation">The load's generation.</param>
    private bool IsCurrent(long generation) => !_disposed && generation == _generation;
}
