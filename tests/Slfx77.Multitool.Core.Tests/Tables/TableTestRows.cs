// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>A rows adapter over test rows that counts each row's child loads and can hold loads behind a gate.</summary>
/// <param name="roots">The roots in source order.</param>
internal sealed class TableTestRows(params TableTestRow[] roots) : ITableRows<TableTestRow>
{
    private readonly Dictionary<TableTestRow, int> _loads = new(ReferenceEqualityComparer.Instance);

    /// <summary>The roots in source order; replace them and call <see cref="RaiseRowsChanged" /> to refresh.</summary>
    public IReadOnlyList<TableTestRow> Roots { get; set; } = roots;

    /// <summary>When set, every child load waits for it.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>The number of child loads asked for in total.</summary>
    public int TotalLoads => _loads.Values.Sum();

    /// <inheritdoc />
    public event EventHandler? RowsChanged;

    /// <summary>The number of times a row's children were asked for.</summary>
    /// <param name="row">A row.</param>
    public int LoadCount(TableTestRow row) => _loads.GetValueOrDefault(row);

    /// <summary>Reports changed rows, as an application does after its source changed.</summary>
    public void RaiseRowsChanged() => RowsChanged?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    public bool CanExpand(TableTestRow row) => row.Expandable || row.Children.Count > 0;

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<TableTestRow>> ChildrenAsync(TableTestRow row,
        CancellationToken cancellationToken)
    {
        _loads[row] = LoadCount(row) + 1;
        if (Gate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        return row.Children.ToArray();
    }

    /// <inheritdoc />
    public bool CanCheck(TableTestRow row) => true;

    /// <inheritdoc />
    public string? CheckBlockedReason(TableTestRow row) => null;

    /// <inheritdoc />
    public TableStatus? Status(TableTestRow row) => null;

    /// <summary>A name, size and type column, as a Details table has.</summary>
    /// <returns>The columns in display order.</returns>
    public static TableColumn<TableTestRow>[] Columns() =>
    [
        new TableColumn<TableTestRow>("name", "Table.Name", TableColumnKind.Text, row => row.Name),
        new TableColumn<TableTestRow>("size", "Table.Size", TableColumnKind.Number, row => row.Size),
        new TableColumn<TableTestRow>("type", "Table.Type", TableColumnKind.Text, row => row.Type)
    ];

    /// <summary>The names of the shown rows in display order.</summary>
    /// <param name="projection">The projection.</param>
    /// <returns>The names.</returns>
    public static string[] Names(TableProjection<TableTestRow> projection) =>
        projection.Rows.Select(row => row.Item.Name).ToArray();
}
