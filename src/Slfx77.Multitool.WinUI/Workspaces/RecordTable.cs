// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One record type in the records table: its comparison columns, its simple list and the Columns page.</summary>
/// <typeparam name="TRow">The application's record row.</typeparam>
public sealed class RecordTable<TRow> where TRow : class
{
    private readonly IReadOnlyList<TableColumn<TRow>> _columns;
    private readonly HashSet<string> _shown;
    private readonly List<CheckBox> _choices = [];
    private readonly bool _hasChecks;
    private string? _simpleOrder;

    /// <summary>Shows a type's records in place of the previous type's.</summary>
    /// <param name="table">The page's table.</param>
    /// <param name="columns">The type's columns, the name first. Columns that are not visible wait on the Columns page.</param>
    /// <param name="rows">The type's records.</param>
    /// <param name="searchFields">A record's searchable texts, for example its name, its IDs and the fields shown.</param>
    /// <param name="localization">The window's display language.</param>
    /// <param name="hasChecks">Whether the records have check boxes. Attach their checks to <see cref="Binding" />.</param>
    public RecordTable(ItemTable table, IReadOnlyList<TableColumn<TRow>> columns, ITableRows<TRow> rows,
        Func<TRow, IEnumerable<string?>> searchFields, LocalizationController localization, bool hasChecks = false)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentOutOfRangeException.ThrowIfZero(columns.Count);
        _columns = columns;
        _hasChecks = hasChecks;
        _shown = [.. columns.Where(column => column.Visible).Select(column => column.Id)];
        Binding = table.Bind(Detailed(), rows, new TableOptions
        {
            Selection = TableSelection.One,
            SharesWidth = true,
            Checks = hasChecks ? TableCheckMode.Rows : TableCheckMode.None,
            CheckAll = hasChecks ? TableCheckAll.Header : TableCheckAll.None
        }, localization,
            searchFields: searchFields);
        var page = new StackPanel { Spacing = 0, Padding = new Thickness(WorkspaceMetrics.Inset, 8, WorkspaceMetrics.Inset, WorkspaceMetrics.Inset) };
        foreach (var column in columns)
        {
            var choice = new CheckBox { Tag = column.Id, IsChecked = _shown.Contains(column.Id), MinWidth = 0 };
            localization.Bind(choice, ContentControl.ContentProperty, column.CaptionKey);
            choice.Click += (_, _) => Choose(column.Id, choice.IsChecked == true);
            _choices.Add(choice);
            page.Children.Add(choice);
        }
        var restore = new Button { Margin = new Thickness(0, 8, 0, 0) };
        localization.BindShared(restore, ContentControl.ContentProperty, "Records.RestoreColumns");
        restore.Click += (_, _) => RestoreColumns();
        page.Children.Add(restore);
        ColumnsPage = page;
        KeepOne();
    }

    /// <summary>The table's rows, selection and order.</summary>
    public ItemTableBinding<TRow> Binding { get; }

    /// <summary>One check box per column and the command that restores the type's own choice.</summary>
    public FrameworkElement ColumnsPage { get; }

    /// <summary>The shown columns of the detailed view, in display order, for example for a CSV.</summary>
    public IReadOnlyList<TableColumn<TRow>> ShownColumns => [.. Detailed().Where(column => column.Kind != TableColumnKind.Check)];

    /// <summary>Shows names only, with the column the list is ordered by.</summary>
    /// <param name="orderColumnId">The column the simple list is ordered by.</param>
    public void ShowSimple(string orderColumnId)
    {
        _simpleOrder = orderColumnId;
        Apply();
        Binding.SetSort(new TableSort(orderColumnId, true));
    }

    /// <summary>Shows the comparison columns.</summary>
    public void ShowDetailed()
    {
        _simpleOrder = null;
        Apply();
    }

    /// <summary>Shows the columns the type starts with.</summary>
    public void RestoreColumns()
    {
        _shown.Clear();
        foreach (var column in _columns.Where(column => column.Visible))
        {
            _shown.Add(column.Id);
        }
        foreach (var choice in _choices)
        {
            choice.IsChecked = _shown.Contains((string)choice.Tag);
        }
        KeepOne();
        Apply();
    }

    private void Choose(string id, bool shown)
    {
        if (shown)
        {
            _shown.Add(id);
        }
        else
        {
            _shown.Remove(id);
        }
        KeepOne();
        Apply();
    }

    private void KeepOne()
    {
        foreach (var choice in _choices)
        {
            choice.IsEnabled = choice.IsChecked != true || _shown.Count > 1;
        }
    }

    private void Apply()
    {
        Binding.SetColumns(_simpleOrder is { } order
            ? [.. Check(), _columns[0] with { Visible = true, Star = true, Width = 1 }, .. _columns.Skip(1).Where(column => column.Id == order).Select(column => column with { Visible = true })]
            : Detailed());
        Binding.ShowsHeader = _simpleOrder is null;
    }

    private List<TableColumn<TRow>> Detailed() =>
        [.. Check(), .. _columns.Where(column => _shown.Contains(column.Id)).Select(column => column with { Visible = true })];

    private TableColumn<TRow>[] Check() => _hasChecks ? [new TableColumn<TRow>("check", "Records.Check", TableColumnKind.Check, static _ => null)] : [];
}
