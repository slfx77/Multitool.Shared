// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     The expansion commands of a table: expand one row, Expand all, and restoring expanded rows after a refresh. Rows
///     whose children are already known, or load at once, publish together; each slower load publishes when it ends.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
internal sealed class TableExpansionCommands<TRow> where TRow : class
{
    private readonly TableExpansionState<TRow> _expansion;
    private readonly TablePublisher<TRow> _publisher;
    private readonly TableRowTree<TRow> _tree;

    /// <summary>Creates the commands over a table's rows, expansion and publisher.</summary>
    /// <param name="tree">The known rows.</param>
    /// <param name="expansion">The expansion state.</param>
    /// <param name="publisher">The publisher.</param>
    internal TableExpansionCommands(TableRowTree<TRow> tree, TableExpansionState<TRow> expansion,
        TablePublisher<TRow> publisher)
    {
        _tree = tree;
        _expansion = expansion;
        _publisher = publisher;
    }

    /// <summary>Expands a known, expandable row, loading its children the first time.</summary>
    /// <param name="item">The row.</param>
    /// <returns>Whether the row is expanded with its children once loading ends.</returns>
    internal Task<bool> ExpandAsync(TRow item)
    {
        _publisher.BeginBulk();
        try
        {
            _expansion.Expand(item);
            if (_tree.IsLoaded(item))
            {
                _expansion.ResumeChildren(item);
            }
            else
            {
                _ = _expansion.EnsureLoad(item);
            }

            _publisher.Publish();
        }
        finally
        {
            _publisher.EndBulk();
        }

        return WaitForChildrenAsync(item);
    }

    /// <summary>
    ///     Expands every expandable row at every depth, loading children as it goes. A row is marked expanded only when
    ///     its turn comes, just before its children load, so a queued row never shows expanded with nothing under it
    ///     and a cancelled Expand all leaves the rows it did not reach collapsed.
    /// </summary>
    /// <param name="cancellationToken">
    ///     Stops expanding further rows; rows already expanded stay expanded, and rows not reached stay collapsed.
    /// </param>
    /// <returns>Completion once every row is expanded.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    internal async Task ExpandAllAsync(CancellationToken cancellationToken)
    {
        var queued = new HashSet<TRow>(ReferenceEqualityComparer.Instance);
        var pending = new Queue<TRow>();
        _publisher.BeginBulk();
        try
        {
            foreach (var known in _tree.Preorder())
            {
                Enqueue(known);
            }

            while (pending.TryDequeue(out var row))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_expansion.IsDisposed)
                {
                    return;
                }

                if (!_tree.Contains(row))
                {
                    continue;
                }

                _expansion.Expand(row);
                var load = _expansion.EnsureLoad(row);
                if (!load.IsCompleted)
                {
                    // Show what has loaded so far, with this row expanded and loading, while its load runs.
                    _publisher.Publish();
                    _publisher.EndBulk();
                    try
                    {
                        await load;
                    }
                    finally
                    {
                        _publisher.BeginBulk();
                    }
                }

                foreach (var child in _tree.ChildrenOf(row))
                {
                    Enqueue(child);
                }
            }
        }
        finally
        {
            // Publish the rows expanded so far, also when cancelled.
            _publisher.Publish();
            _publisher.EndBulk();
        }

        void Enqueue(TRow candidate)
        {
            if (_publisher.CanExpand(candidate) && queued.Add(candidate))
            {
                pending.Enqueue(candidate);
            }
        }
    }

    /// <summary>After a refresh, starts the loads of the expanded roots; their expanded descendants follow as they load.</summary>
    internal void ReloadExpanded()
    {
        foreach (var root in _tree.Roots)
        {
            if (_expansion.IsExpanded(root) && _publisher.CanExpand(root))
            {
                _ = _expansion.EnsureLoad(root);
            }
        }
    }

    /// <summary>Waits until a row's children have loaded, or the row collapsed, left the tree or failed to load.</summary>
    /// <param name="item">An expanded row.</param>
    /// <returns>Whether the row is expanded with its children.</returns>
    private async Task<bool> WaitForChildrenAsync(TRow item)
    {
        while (!_expansion.IsDisposed && _expansion.IsExpanded(item) && _tree.Contains(item) &&
               !_tree.IsLoaded(item))
        {
            await _expansion.EnsureLoad(item);
        }

        return !_expansion.IsDisposed && _expansion.IsExpanded(item) && _tree.IsLoaded(item);
    }
}
