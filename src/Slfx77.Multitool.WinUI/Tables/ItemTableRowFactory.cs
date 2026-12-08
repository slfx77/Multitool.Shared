// SPDX-License-Identifier: 0BSD

using System.ComponentModel;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     Builds each row's cells from the same shown columns as the header, so a table never repeats its column list:
///     a text cell for text, number, size, duration and date columns, the application's template for a custom column,
///     and the check cell for the check column. Each row template root keeps its cells while it is recycled and is
///     rebuilt only when the column set changes.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     A row reads its cells from the columns when it is shown, when its row object raises
///     <see cref="INotifyPropertyChanged.PropertyChanged" /> (on the UI thread) while the row is loaded, when its published
///     check changes, and on <see cref="ItemTableBinding{TRow}.RefreshCells" />. The column that names the row is the
///     first text column, or else the first column that is not a check column; it is drawn in the normal text colour,
///     every other text cell in the secondary colour, as BMT's Details rows are. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableRowFactory<TRow> where TRow : class
{
    private readonly string _prefix;
    private readonly ItemTableStyles _styles;
    private readonly IReadOnlyDictionary<string, DataTemplate> _templates;
    private readonly ItemTableCheckCells<TRow> _checks;
    private TableColumn<TRow>[] _columns = [];
    private int _nameIndex = -1;
    private object _schema = new();

    /// <summary>Creates the factory of one binding with no columns.</summary>
    /// <param name="styles">The table's look.</param>
    /// <param name="templates">The custom columns' templates by identity; the binding keeps them current.</param>
    /// <param name="checks">The check cells.</param>
    /// <param name="prefix">The table's automation identity.</param>
    internal ItemTableRowFactory(ItemTableStyles styles, IReadOnlyDictionary<string, DataTemplate> templates,
        ItemTableCheckCells<TRow> checks, string prefix)
    {
        _styles = styles;
        _templates = templates;
        _checks = checks;
        _prefix = prefix;
    }

    /// <summary>The shown columns in display order.</summary>
    internal IReadOnlyList<TableColumn<TRow>> Columns => _columns;

    /// <summary>
    ///     Rejects what the rows cannot draw and inconsistent options, before anything changes: expandable rows,
    ///     status and icon cells, a check column without checks, a custom column without a template, a header check-all
    ///     without a check column, and two columns with one identity.
    /// </summary>
    /// <param name="columns">The columns.</param>
    /// <param name="options">The options.</param>
    /// <param name="templates">The custom columns' templates.</param>
    internal static void Validate(IReadOnlyList<TableColumn<TRow>> columns, TableOptions options,
        IReadOnlyDictionary<string, DataTemplate> templates)
    {
        if (options.Expansion != TableExpansion.None)
        {
            throw new NotSupportedException("The item table draws flat lists; it does not draw expandable rows.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var hasCheck = false;
        foreach (var column in columns)
        {
            if (column is null)
            {
                throw new ArgumentException("A column is null.", nameof(columns));
            }

            if (!ids.Add(column.Id))
            {
                throw new ArgumentException($"Two columns are named {column.Id}.", nameof(columns));
            }

            switch (column.Kind)
            {
                case TableColumnKind.Status or TableColumnKind.Icon:
                    throw new NotSupportedException($"The item table does not draw {column.Kind} cells.");
                case TableColumnKind.Check when options.Checks == TableCheckMode.None:
                    throw new ArgumentException("A check column needs a table with checks.", nameof(columns));
                case TableColumnKind.Check:
                    hasCheck = true;
                    break;
                case TableColumnKind.Custom when !templates.ContainsKey(column.Id):
                    throw new ArgumentException($"The custom column {column.Id} has no cell template.", nameof(columns));
            }
        }

        if (options.CheckAll == TableCheckAll.Header && !hasCheck)
        {
            throw new ArgumentException("A header check-all needs a check column.", nameof(options));
        }
    }

    /// <summary>Takes a new column set; every row is rebuilt when it is next shown or laid out.</summary>
    /// <param name="shown">The shown columns in display order.</param>
    internal void SetSchema(IReadOnlyList<TableColumn<TRow>> shown)
    {
        _columns = shown.ToArray();
        _nameIndex = Array.FindIndex(_columns, column => column.Kind == TableColumnKind.Text);
        if (_nameIndex < 0)
        {
            _nameIndex = Array.FindIndex(_columns, column => column.Kind != TableColumnKind.Check);
        }

        Invalidate();
    }

    /// <summary>Marks every row for rebuilding, such as after a custom column's template was replaced.</summary>
    internal void Invalidate() => _schema = new object();

    /// <summary>A row's name: the text of the column that names it, or empty.</summary>
    /// <param name="item">The application's row.</param>
    internal string NameOf(TRow item) => _nameIndex >= 0 ? _columns[_nameIndex].GetText(item) : string.Empty;

    /// <summary>Shows a row in a row template root, building its cells first when the column set changed.</summary>
    /// <param name="grid">The row template root.</param>
    /// <param name="row">The shown row, or null when the root holds none.</param>
    /// <param name="widths">The header's laid-out widths, or null before the header is laid out.</param>
    /// <param name="refill">Whether to read the cells again when the row and its column set are unchanged.</param>
    internal void Show(Grid grid, TableRow<TRow>? row, double[]? widths, bool refill)
    {
        // A root recycled from an earlier binding carries that binding's view; it follows nothing once unloaded.
        if (grid.Tag is not RowView view || !ReferenceEquals(view.Factory, this))
        {
            view = new RowView(this, grid);
            grid.Tag = view;
        }

        view.Show(row, widths, refill);
    }

    /// <summary>Lets a row follow its row object while it is loaded, and stop when it unloads.</summary>
    /// <param name="grid">The row template root.</param>
    /// <param name="live">Whether the root is in the visual tree.</param>
    internal void SetLive(Grid grid, bool live)
    {
        if (grid.Tag is RowView view && ReferenceEquals(view.Factory, this))
        {
            view.SetLive(live);
        }
    }

    /// <summary>Stops a row following its row objects when the binding is disposed.</summary>
    /// <param name="grid">The row template root.</param>
    internal void Release(Grid grid)
    {
        if (grid.Tag is RowView view && ReferenceEquals(view.Factory, this))
        {
            view.Release();
            grid.Tag = null;
        }
    }

    /// <summary>Names a realized container after its row for assistive technology.</summary>
    /// <param name="container">The row's container.</param>
    /// <param name="item">The application's row.</param>
    internal void NameContainer(GridViewItem container, TRow item)
    {
        AutomationProperties.SetAutomationId(container, _prefix + ".Row");
        AutomationProperties.SetName(container, NameOf(item));
    }

    /// <summary>
    ///     The widest text a column shows for the given rows, measured off screen with its cell look, so rows that
    ///     are not realized take part in a fit. A check or custom column measures nothing here.
    /// </summary>
    /// <param name="index">The column.</param>
    /// <param name="rows">The shown rows.</param>
    /// <returns>The desired width in DIPs, with the cell's margin.</returns>
    internal double MeasureTexts(int index, IReadOnlyList<TableRow<TRow>> rows)
    {
        if (index < 0 || index >= _columns.Length ||
            _columns[index].Kind is TableColumnKind.Check or TableColumnKind.Custom)
        {
            return 0;
        }

        var column = _columns[index];
        var probe = CreateText(column, index == _nameIndex);
        probe.TextWrapping = TextWrapping.NoWrap;
        var width = 0d;
        foreach (var row in rows)
        {
            var text = column.GetText(row.Item);
            if (text.Length == 0)
            {
                continue;
            }

            probe.Text = text;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            width = Math.Max(width, probe.DesiredSize.Width);
        }

        return width;
    }

    /// <summary>Creates the cell of one column.</summary>
    /// <param name="index">The column.</param>
    private FrameworkElement CreateCell(int index)
    {
        var column = _columns[index];
        return column.Kind switch
        {
            TableColumnKind.Check => _checks.CreateRowCell(),
            TableColumnKind.Custom => new ContentPresenter
            {
                Style = _styles.CustomCell,
                ContentTemplate = _templates[column.Id]
            },
            _ => CreateText(column, index == _nameIndex)
        };
    }

    /// <summary>A text cell with its column's look: name or secondary colour, right edge for numbers, monospace face.</summary>
    /// <param name="column">A text-bearing column.</param>
    /// <param name="isName">Whether the column names the row.</param>
    private TextBlock CreateText(TableColumn<TRow> column, bool isName)
    {
        var text = new TextBlock { Style = isName ? _styles.NameCell : _styles.Cell };
        if (ItemTableHeader<TRow>.IsRightAligned(column.Kind))
        {
            text.TextAlignment = TextAlignment.Right;
        }

        if (column.Monospace)
        {
            text.FontFamily = _styles.Monospace;
        }

        return text;
    }

    /// <summary>Reads one cell from its row.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="column">Its column.</param>
    /// <param name="row">The shown row.</param>
    private void Fill(FrameworkElement cell, TableColumn<TRow> column, TableRow<TRow> row)
    {
        var item = row.Item;
        switch (cell)
        {
            case Border check:
                ItemTableCheckCells<TRow>.ShowRowCell(check, row, NameOf(item));
                return;
            case ContentPresenter presenter:
                presenter.Content = item;
                break;
            case TextBlock text:
                text.Text = column.GetText(item);
                break;
        }

        if (column.ToolTip?.Invoke(item) is { Length: > 0 } tip)
        {
            ToolTipService.SetToolTip(cell, tip);
        }
        else
        {
            cell.ClearValue(ToolTipService.ToolTipProperty);
        }
    }

    /// <summary>One row template root's cells and the row objects it follows.</summary>
    private sealed class RowView
    {
        private readonly ItemTableRowFactory<TRow> _factory;
        private readonly Grid _grid;
        private FrameworkElement[] _cells = [];
        private bool _live;
        private INotifyPropertyChanged? _observedItem;
        private TableRow<TRow>? _observedRow;
        private TableRow<TRow>? _row;
        private object? _schema;

        /// <summary>Adopts an empty row template root.</summary>
        /// <param name="factory">The factory of the current binding.</param>
        /// <param name="grid">The root.</param>
        internal RowView(ItemTableRowFactory<TRow> factory, Grid grid)
        {
            _factory = factory;
            _grid = grid;
        }

        /// <summary>The factory of the binding this view belongs to.</summary>
        internal ItemTableRowFactory<TRow> Factory => _factory;

        /// <summary>Shows a row, building the cells for the current column set when needed.</summary>
        /// <param name="row">The shown row, or null.</param>
        /// <param name="widths">The header's laid-out widths, or null.</param>
        /// <param name="refill">Whether to read the cells again when nothing else changed.</param>
        internal void Show(TableRow<TRow>? row, double[]? widths, bool refill)
        {
            var changed = !ReferenceEquals(_row, row);
            if (changed)
            {
                Unobserve();
                _row = row;
            }

            if (row is null)
            {
                return;
            }

            var rebuilt = !ReferenceEquals(_schema, _factory._schema);
            if (rebuilt)
            {
                Build(widths);
            }

            if (changed || rebuilt || refill)
            {
                Fill();
            }

            if (_live)
            {
                Observe();
            }
        }

        /// <summary>Follows the row's objects while the root is loaded, reading the cells again on load.</summary>
        /// <param name="live">Whether the root is in the visual tree.</param>
        internal void SetLive(bool live)
        {
            _live = live;
            if (!live)
            {
                Unobserve();
                return;
            }

            if (_row is not null && ReferenceEquals(_schema, _factory._schema))
            {
                Fill();
                Observe();
            }
        }

        /// <summary>Stops following the row's objects and forgets the row.</summary>
        internal void Release()
        {
            Unobserve();
            _row = null;
            _live = false;
        }

        /// <summary>Replaces the cells with one per shown column, at the header's widths when they are known.</summary>
        /// <param name="widths">The header's laid-out widths, or null.</param>
        private void Build(double[]? widths)
        {
            _grid.Children.Clear();
            _grid.ColumnDefinitions.Clear();
            var columns = _factory._columns;
            _cells = new FrameworkElement[columns.Length];
            for (var index = 0; index < columns.Length; index++)
            {
                _grid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = widths is { } known && known.Length == columns.Length
                        ? new GridLength(known[index], GridUnitType.Pixel)
                        : new GridLength(1, GridUnitType.Star)
                });
                var cell = _factory.CreateCell(index);
                Grid.SetColumn(cell, index);
                _grid.Children.Add(cell);
                _cells[index] = cell;
            }

            _schema = _factory._schema;
        }

        /// <summary>Reads every cell from the shown row; cells of an older column set wait for their rebuild.</summary>
        private void Fill()
        {
            if (_row is not { } row || !ReferenceEquals(_schema, _factory._schema))
            {
                return;
            }

            var columns = _factory._columns;
            for (var index = 0; index < _cells.Length && index < columns.Length; index++)
            {
                _factory.Fill(_cells[index], columns[index], row);
            }
        }

        /// <summary>Follows the shown row object's changes and its published check.</summary>
        private void Observe()
        {
            if (_row is not { } row)
            {
                return;
            }

            if (!ReferenceEquals(_observedRow, row))
            {
                Unobserve();
                _observedRow = row;
                row.PropertyChanged += Row_PropertyChanged;
                _observedItem = row.Item as INotifyPropertyChanged;
                if (_observedItem is not null)
                {
                    _observedItem.PropertyChanged += Item_PropertyChanged;
                }
            }
        }

        /// <summary>Stops following the row objects.</summary>
        private void Unobserve()
        {
            if (_observedRow is { } row)
            {
                row.PropertyChanged -= Row_PropertyChanged;
            }

            if (_observedItem is { } item)
            {
                item.PropertyChanged -= Item_PropertyChanged;
            }

            _observedRow = null;
            _observedItem = null;
        }

        /// <summary>Reads the cells again after the application's row changed.</summary>
        /// <param name="sender">The row object.</param>
        /// <param name="args">Unused: every cell is read again.</param>
        private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs args) => Fill();

        /// <summary>Reads the cells again after the projection published the row's check or state.</summary>
        /// <param name="sender">The shown row.</param>
        /// <param name="args">Unused: every cell is read again.</param>
        private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs args) => Fill();
    }
}
