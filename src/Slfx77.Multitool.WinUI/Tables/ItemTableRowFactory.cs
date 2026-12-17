// SPDX-License-Identifier: 0BSD

using System.ComponentModel;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     Builds each row's cells from the same shown columns as the header, so a table never repeats its column list:
///     a text cell for text, number, size, duration and date columns, a coloured text cell for a status column
///     (<see cref="ItemTableStatusCell" />), a picture for an icon column (<see cref="ItemTableIconCell" />), the
///     application's template for a custom column, and the check cell for the check column. In a tree the naming cell
///     also carries the row's indent and chevron, then
///     its check box, so there the check column has no slot of its own, and in a list in sections a section header row
///     is one cell across the row (<see cref="ItemTableTreeCells{TRow}" />).
///     Each row template root keeps its cells while it is recycled and is rebuilt only when the column set changes or
///     it moves between a section header and an entry.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     A row reads its cells from the columns when it is shown, when its row object raises
///     <see cref="INotifyPropertyChanged.PropertyChanged" /> (on the UI thread) while the row is loaded, when its published
///     check changes, and on <see cref="ItemTableBinding{TRow}.RefreshCells" />. The column that names the row is the
///     first text column, or else the first column that is not a check column. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableRowFactory<TRow> where TRow : class
{
    private readonly Brush _linkColor;
    private readonly Action<TRow, string> _openLink;
    private readonly string _prefix;
    private readonly ItemTableStyles _styles;
    private readonly IReadOnlyDictionary<string, DataTemplate> _templates;
    private readonly ItemTableCheckCells<TRow> _checks;
    private readonly ItemTableTreeCells<TRow> _tree;
    private TableColumn<TRow>[] _columns = [];
    private int _nameIndex = -1;
    private bool _nestsCheck;
    private object _schema = new();

    /// <summary>Creates the factory of one binding with no columns.</summary>
    /// <param name="styles">The table's look.</param>
    /// <param name="templates">The custom columns' templates by identity; the binding keeps them current.</param>
    /// <param name="checks">The check cells.</param>
    /// <param name="tree">The cells that show the table's shape.</param>
    /// <param name="prefix">The table's automation identity.</param>
    /// <param name="linkColor">The color of links in cells.</param>
    /// <param name="openLink">Reports a link's row and column when it is opened.</param>
    internal ItemTableRowFactory(ItemTableStyles styles, IReadOnlyDictionary<string, DataTemplate> templates,
        ItemTableCheckCells<TRow> checks, ItemTableTreeCells<TRow> tree, string prefix, Brush linkColor, Action<TRow, string> openLink)
    {
        _linkColor = linkColor;
        _openLink = openLink;
        _styles = styles;
        _templates = templates;
        _checks = checks;
        _tree = tree;
        _prefix = prefix;
    }

    /// <summary>The columns that take a slot in the header and the rows, in display order.</summary>
    internal IReadOnlyList<TableColumn<TRow>> Columns => _columns;

    /// <summary>
    ///     Takes a new column set; every row is rebuilt when it is next shown or laid out. In a tree the check column
    ///     takes no slot: each row's check box sits in its naming cell after the indent and chevron, as in BMT's and
    ///     OTV's trees.
    /// </summary>
    /// <param name="shown">The shown columns in display order.</param>
    /// <returns>The columns that take a slot in the header and the rows (<see cref="Columns" />).</returns>
    internal IReadOnlyList<TableColumn<TRow>> SetSchema(IReadOnlyList<TableColumn<TRow>> shown)
    {
        var slotted = shown.Where(column => column.Kind != TableColumnKind.Check).ToArray();
        _nestsCheck = _tree.WrapsNameCell && slotted.Length < shown.Count && NamingIndex(slotted) >= 0;
        _columns = _nestsCheck ? slotted : shown.ToArray();
        _nameIndex = NamingIndex(_columns);
        Invalidate();
        return _columns;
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

    /// <summary>Names a realized container after its row for assistive technology, with its tree level in a tree.</summary>
    /// <param name="container">The row's container.</param>
    /// <param name="row">The shown row.</param>
    internal void NameContainer(GridViewItem container, TableRow<TRow> row)
    {
        AutomationProperties.SetAutomationId(container, _prefix + ".Row");
        AutomationProperties.SetName(container, NameOf(row.Item));
        AutomationProperties.SetLevel(container, _tree.ShowsLevels ? row.Depth + 1 : 0);
    }

    /// <summary>
    ///     The widest text a column shows for the given rows, measured off screen with its cell look, so rows that
    ///     are not realized take part in a fit; a tree row's naming text adds its indent, chevron and check box, and a
    ///     section header, which spans the columns, is left out. A check or custom column measures nothing here.
    /// </summary>
    /// <param name="index">The column.</param>
    /// <param name="rows">The shown rows.</param>
    /// <returns>The desired width in DIPs, with the cell's margin.</returns>
    internal double MeasureTexts(int index, IReadOnlyList<TableRow<TRow>> rows)
    {
        if (index < 0 || index >= _columns.Length ||
            _columns[index].Kind is TableColumnKind.Check or TableColumnKind.Custom or TableColumnKind.Icon)
        {
            return 0;
        }

        var column = _columns[index];
        var probe = CreateText(column, index);
        probe.TextWrapping = TextWrapping.NoWrap;
        var width = 0d;
        foreach (var row in rows)
        {
            var text = TextOf(column, row.Item);
            if (text.Length == 0 || _tree.IsHeader(row))
            {
                continue;
            }

            probe.Text = text;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var leading = index == _nameIndex ? _tree.LeadingWidth(row, _nestsCheck) : 0;
            width = Math.Max(width, probe.DesiredSize.Width + leading);
        }

        return width;
    }

    /// <summary>
    ///     The column that names a row: the first text column, else the first column that is not a check column.
    /// </summary>
    /// <param name="columns">The columns in display order.</param>
    /// <returns>Its index, or -1.</returns>
    private static int NamingIndex(TableColumn<TRow>[] columns)
    {
        var index = Array.FindIndex(columns, column => column.Kind == TableColumnKind.Text);
        return index >= 0 ? index : Array.FindIndex(columns, column => column.Kind != TableColumnKind.Check);
    }

    /// <summary>Creates the cell of one column; a tree row's naming cell carries its indent, chevron and check box.</summary>
    /// <param name="index">The column.</param>
    private FrameworkElement CreateCell(int index)
    {
        var column = _columns[index];
        FrameworkElement cell = column.Kind switch
        {
            TableColumnKind.Check => _checks.CreateRowCell(),
            TableColumnKind.Icon => ItemTableIconCell.Create(_styles),
            TableColumnKind.Custom => new ContentPresenter
            {
                Style = _styles.CustomCell,
                ContentTemplate = _templates[column.Id]
            },
            _ => CreateText(column, index)
        };
        if (index != _nameIndex || !_tree.WrapsNameCell)
        {
            return cell;
        }

        return _tree.Wrap(cell, _nestsCheck ? _checks.CreateRowCell() : null);
    }

    /// <summary>A text cell with its column's look: right edge for numbers, smaller and muted, over several lines, monospace face.</summary>
    /// <param name="column">A text-bearing column.</param>
    /// <param name="index">The column's place among the shown ones.</param>
    private TextBlock CreateText(TableColumn<TRow> column, int index)
    {
        var text = new TextBlock { Style = index == _nameIndex ? _styles.NameCell : _styles.Cell };
        if (column.Minor)
        {
            text.Style = _styles.MinorCell;
        }
        if (column.IsRightAligned)
        {
            text.TextAlignment = TextAlignment.Right;
            text.Margin = index < _columns.Length - 1 ? ItemTableHeader<TRow>.NumberMargin(!_columns[index + 1].IsRightAligned) : default;
        }

        if (column.Wrap)
        {
            text.TextWrapping = TextWrapping.Wrap;
            text.TextTrimming = TextTrimming.None;
            text.LineHeight = column.Minor ? 17 : 20;
            text.Margin = new Thickness(0, 5, text.Margin.Right, 3);
        }

        if (column.Monospace)
        {
            text.FontFamily = _styles.Monospace;
        }

        return text;
    }

    // A cell that does not wrap keeps to one line, so every row is as high as the others.
    private static string TextOf(TableColumn<TRow> column, TRow item) =>
        column.Wrap ? column.GetText(item) : column.GetText(item).ReplaceLineEndings(" ").Replace("\t", "  ", StringComparison.Ordinal);

    /// <summary>Reads one cell from its row.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="column">Its column.</param>
    /// <param name="row">The shown row.</param>
    private void Fill(FrameworkElement cell, TableColumn<TRow> column, TableRow<TRow> row)
    {
        var item = row.Item;
        var inner = ItemTableTreeCells<TRow>.Inner(cell);
        if (!ReferenceEquals(inner, cell))
        {
            _tree.ShowTreeCell(cell, row, NameOf(item));
            cell = inner;
        }

        string? detail = null;
        switch (cell)
        {
            case Border check:
                ItemTableCheckCells<TRow>.ShowRowCell(check, row, NameOf(item));
                return;
            case ContentPresenter presenter:
                presenter.Content = item;
                break;
            case Grid icon when column.Kind == TableColumnKind.Icon:
                ItemTableIconCell.Show(icon, column.Value(item));
                break;
            case TextBlock text:
                string shown = TextOf(column, item);
                if (shown.Length > 0 && column.IsLink?.Invoke(item) == true)
                {
                    LinkText.Show(text, shown, _linkColor, () => _openLink(item, column.Id));
                }
                else
                {
                    text.Text = shown;
                }
                if (column.Kind == TableColumnKind.Status)
                {
                    detail = ItemTableStatusCell.Paint(text, column.Value(item), _styles);
                }

                break;
        }

        if ((column.ToolTip?.Invoke(item) ?? detail) is { Length: > 0 } tip)
        {
            ToolTipService.SetToolTip(cell, tip);
        }
        else
        {
            cell.ClearValue(ToolTipService.ToolTipProperty);
        }
    }

    /// <summary>Reads a section header row: its check, its title from the naming column and that column's tooltip.</summary>
    /// <param name="cell">The header's one cell.</param>
    /// <param name="row">The shown header row.</param>
    private void FillHeader(FrameworkElement cell, TableRow<TRow> row)
    {
        var tip = _nameIndex >= 0 ? _columns[_nameIndex].ToolTip?.Invoke(row.Item) : null;
        _tree.ShowHeader(cell, row, NameOf(row.Item), tip);
    }

    /// <summary>One row template root's cells and the row objects it follows.</summary>
    private sealed class RowView
    {
        private readonly ItemTableRowFactory<TRow> _factory;
        private readonly Grid _grid;
        private FrameworkElement[] _cells = [];
        private bool _header;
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

            var header = _factory._tree.IsHeader(row);
            var rebuilt = !ReferenceEquals(_schema, _factory._schema) || header != _header;
            if (rebuilt)
            {
                Build(widths, header);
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

        /// <summary>
        ///     Replaces the cells with one per shown column, at the header's widths when they are known, or for a section
        ///     header with its one cell across those columns.
        /// </summary>
        /// <param name="widths">The header's laid-out widths, or null.</param>
        /// <param name="header">Whether the row is a section header.</param>
        private void Build(double[]? widths, bool header)
        {
            _grid.Children.Clear();
            _grid.ColumnDefinitions.Clear();
            var columns = _factory._columns;
            for (var index = 0; index < columns.Length; index++)
            {
                _grid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = widths is { } known && known.Length == columns.Length
                        ? new GridLength(known[index], GridUnitType.Pixel)
                        : new GridLength(1, GridUnitType.Star)
                });
            }

            if (header)
            {
                _grid.Background = _factory._styles.GroupBackground;
                var cell = _factory._tree.CreateHeader();
                Grid.SetColumnSpan(cell, Math.Max(1, columns.Length));
                _grid.Children.Add(cell);
                _cells = [cell];
            }
            else
            {
                _grid.ClearValue(Panel.BackgroundProperty);
                _cells = new FrameworkElement[columns.Length];
                for (var index = 0; index < columns.Length; index++)
                {
                    var cell = _factory.CreateCell(index);
                    Grid.SetColumn(cell, index);
                    _grid.Children.Add(cell);
                    _cells[index] = cell;
                }
            }

            _header = header;
            _schema = _factory._schema;
        }

        /// <summary>Reads every cell from the shown row; cells of an older column set or kind wait for their rebuild.</summary>
        private void Fill()
        {
            if (_row is not { } row || !ReferenceEquals(_schema, _factory._schema) ||
                _header != _factory._tree.IsHeader(row))
            {
                return;
            }

            if (_header)
            {
                _factory.FillHeader(_cells[0], row);
                return;
            }

            var columns = _factory._columns;
            for (var index = 0; index < _cells.Length && index < columns.Length; index++)
            {
                _factory.Fill(_cells[index], columns[index], row);
            }

            SpreadName(row);
        }

        /// <summary>Lets a folder's name run over the empty cells after it, such as the size only its files have.</summary>
        /// <param name="row">The shown row.</param>
        private void SpreadName(TableRow<TRow> row)
        {
            var name = _factory._nameIndex;
            if (name < 0 || name >= _cells.Length)
            {
                return;
            }
            var span = 1;
            while (row.CanExpand && name + span < _cells.Length && _cells[name + span] is TextBlock { Text.Length: 0 })
            {
                span++;
            }
            if (Grid.GetColumnSpan(_cells[name]) != span)
            {
                Grid.SetColumnSpan(_cells[name], span);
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
