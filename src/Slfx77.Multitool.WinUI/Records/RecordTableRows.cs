// SPDX-License-Identifier: 0BSD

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

    public bool CanExpand(RecordNode row) => row.LoadChildrenAsync is not null;

    public ValueTask<IReadOnlyList<RecordNode>> ChildrenAsync(RecordNode row, CancellationToken cancellationToken) =>
        row.LoadChildrenAsync?.Invoke(cancellationToken) ?? ValueTask.FromResult<IReadOnlyList<RecordNode>>([]);

    public bool CanCheck(RecordNode row) => false;

    public string? CheckBlockedReason(RecordNode row) => null;

    public TableStatus? Status(RecordNode row) => null;
}
