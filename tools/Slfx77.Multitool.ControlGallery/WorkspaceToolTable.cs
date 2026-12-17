// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>A row of a tool's sample table: its cells in column order, and the rows under it.</summary>
internal sealed class ToolRow(string id, params object?[] cells)
{
    internal string Id { get; } = id;
    internal object?[] Cells { get; } = cells;
    internal IReadOnlyList<ToolRow> Children { get; init; } = [];
}

/// <summary>A column of a tool's sample table. Without a width it takes the rest.</summary>
internal sealed record ToolColumn(string Name, double Width = double.NaN, TableColumnKind Kind = TableColumnKind.Text)
{
    internal bool Wrap { get; init; }
    internal bool Monospace { get; init; }
    internal bool Minor { get; init; }

    /// <summary>Whether a number stands at the left, as a row's own number does.</summary>
    internal bool AlignStart { get; init; }

    /// <summary>Whether the column grows with the window, half as much as the first one. <see cref="Width" /> is then its least width.</summary>
    internal bool Grows { get; init; }

    /// <summary>The least width of the column that takes the rest.</summary>
    internal double Least { get; init; } = 174;

    /// <summary>What the column sorts by when that isn't its own cell.</summary>
    internal Func<ToolRow, object?>? Order { get; init; }
}

/// <summary>The shared table over a tool's sample rows, with checks and a tree when the tool has them.</summary>
internal sealed class WorkspaceToolTable : IAsyncDisposable
{
    private readonly BrowserSession _session = new();

    private WorkspaceToolTable(IReadOnlyList<ToolRow> rows) => Rows = rows;

    internal IReadOnlyList<ToolRow> Rows { get; }
    internal ItemTable View { get; } = new();
    internal ItemTableBinding<ToolRow> Binding { get; private set; } = null!;
    internal TableChecks<ToolRow>? Checks { get; private set; }
    internal IReadOnlyList<TableColumn<ToolRow>> Columns { get; private set; } = [];

    internal static async Task<WorkspaceToolTable> CreateAsync(string site, LocalizationController localization, IReadOnlyList<ToolColumn> columns,
        IReadOnlyList<ToolRow> rows, bool checks = false, string? order = null)
    {
        var table = new WorkspaceToolTable(rows);
        bool tree = rows.Any(row => row.Children.Count > 0);
        List<TableColumn<ToolRow>> all = [.. columns.Select(Column)];
        if (checks) all.Insert(0, new TableColumn<ToolRow>("check", "Checked", TableColumnKind.Check, static _ => null));
        table.Columns = all;
        table.Binding = table.View.Bind(all, new Source(rows), new TableOptions
        {
            Checks = !checks ? TableCheckMode.None : tree ? TableCheckMode.Tree : TableCheckMode.Rows,
            CheckAll = checks && !tree ? TableCheckAll.Header : TableCheckAll.None,
            Expansion = tree ? TableExpansion.Rows : TableExpansion.None, Selection = TableSelection.One, SharesWidth = columns.All(static column => !double.IsNaN(column.Width) && !column.Grows),
            DefaultSort = order is null ? TableSort.None : new TableSort(order, true)
        }, localization, searchFields: static row => [row.Id]);
        if (checks)
        {
            await table._session.ReplaceAsync(new FolderAssetSource(Path.Combine(site, "bmt-tools")));
            string source = table._session.Current!.Source!.Id;
            table.Checks = table.Binding.AttachChecks(table._session.Current, row => new AssetReference(source, row.Id));
        }
        if (tree) await table.Binding.ExpandAllAsync();
        return table;
    }

    public async ValueTask DisposeAsync()
    {
        View.Dispose();
        await _session.DisposeAsync();
    }

    /// <summary>A size as the tools show it.</summary>
    internal static string Size(long bytes) => bytes switch
    {
        < 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes:N0} B"),
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024d:0.0} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1048576d:0.00} MB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1073741824d:0.00} GB")
    };

    private static TableColumn<ToolRow> Column(ToolColumn column, int index)
    {
        bool rest = double.IsNaN(column.Width);
        return new TableColumn<ToolRow>(column.Name, column.Name, column.Kind, column.Order ?? (row => row.Cells[index]))
        {
            Width = rest ? 2 : column.Grows ? 1 : column.Width, Star = rest || column.Grows, MinWidth = rest ? column.Least : column.Grows ? column.Width : 40, Wrap = column.Wrap, Monospace = column.Monospace, Minor = column.Minor, AlignStart = column.AlignStart,
            Text = row => row.Cells[index] switch
            {
                long bytes when column.Kind == TableColumnKind.Bytes => Size(bytes),
                TableStatus status => status.Text,
                IFormattable value => value.ToString("N0", CultureInfo.CurrentCulture),
                var value => value as string
            }
        };
    }

    private sealed class Source(IReadOnlyList<ToolRow> rows) : ITableRows<ToolRow>
    {
        public IReadOnlyList<ToolRow> Roots { get; } = rows;
        public bool CanExpand(ToolRow row) => row.Children.Count > 0;
        public ValueTask<IReadOnlyList<ToolRow>> ChildrenAsync(ToolRow row, CancellationToken cancellationToken) => ValueTask.FromResult(row.Children);
        public bool CanCheck(ToolRow row) => true;
        public string? CheckBlockedReason(ToolRow row) => null;
        public TableStatus? Status(ToolRow row) => null;
        public event EventHandler? RowsChanged { add { } remove { } }
    }
}
