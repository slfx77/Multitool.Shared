// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Records;

internal sealed class RecordTableRows : ITableRows<RecordNode>
{
    public IReadOnlyList<RecordNode> Roots { get; private set; } = [];

    public event EventHandler? RowsChanged;

    internal void Replace(IReadOnlyList<RecordNode> roots)
    {
        Roots = roots;
        RowsChanged?.Invoke(this, EventArgs.Empty);
    }

    internal static IEnumerable<string?> SearchFields(RecordNode row) => [row.DisplayName, row.Id, row.Kind, row.Detail];

    internal void RevealKnownMatches(TableProjection<RecordNode> projection, string query)
    {
        if (string.IsNullOrWhiteSpace(query) || !Roots.Any(row => row.KnownChildren is { Count: > 0 }))
        {
            return;
        }

        using var search = new BrowserFilterController<RecordNode>(SearchFields, row => row.KnownChildren ?? [], _ => true);
        search.SetFilter(query);
        search.ReplaceItems(Roots);
        foreach (var group in search.VisibleItems)
        {
            if (group.KnownChildren is { Count: > 0 } && projection.IsKnown(group) && !projection.IsExpanded(group))
            {
                // Known children complete synchronously, so a nested group is available on the next iteration.
                _ = projection.ExpandAsync(group);
            }
        }
    }

    public bool CanExpand(RecordNode row) => row.KnownChildren is { } children
        ? children.Count > 0
        : row.LoadChildrenAsync is not null;

    public ValueTask<IReadOnlyList<RecordNode>> ChildrenAsync(RecordNode row, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return row.KnownChildren is { } children
            ? ValueTask.FromResult(children)
            : row.LoadChildrenAsync?.Invoke(cancellationToken) ?? ValueTask.FromResult<IReadOnlyList<RecordNode>>([]);
    }

    public bool CanCheck(RecordNode row) => false;

    public string? CheckBlockedReason(RecordNode row) => null;

    public TableStatus? Status(RecordNode row) => null;
}
