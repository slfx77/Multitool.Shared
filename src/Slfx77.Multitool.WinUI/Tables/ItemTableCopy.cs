// SPDX-License-Identifier: 0BSD
// Owned NMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Diagnostics.CodeAnalysis;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The row menu: the application's entries for the row, asked for through
///     <see cref="ItemTableBinding{TRow}.ContextRequested" />, then a separator and the cell Copy. A right-click or
///     press-and-hold copies the text of the cell under the pointer; the context-menu key or Shift+F10 on a row offers a
///     Copy submenu with one entry per shown column that has text. The value is taken when the menu opens and is copied
///     only while the same row still holds the same container. In Thumbnail mode a tile's menu holds the application's
///     entries only, as the Shared gallery adds its table's Copy only in List mode.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     Lifted from Shared <c>TableState</c> (ListView_ContextRequested, ResolveCopyTarget, CreateContextCopy,
///     CreateColumnCopy, CreateCopyItem, GetCellValue and CopyText; TableState.cs:1245-1300, 1409-1545, 1649-1656).
///     Because the rows are built from the columns, a cell's text is the column's text for the row rather than a
///     search of the row's visual tree, and a check or icon column offers nothing to copy (TableState.cs:1433). The menu
///     is composed as the Shared gallery composes its item menu (ThumbnailGalleryInteraction.ComposeContextMenu): the
///     application's entries first, then the table's Copy after a separator. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableCopy<TRow> where TRow : class
{
    private readonly Func<IReadOnlyList<TableColumn<TRow>>> _columns;
    private readonly Func<bool> _copiesCells;
    private readonly Func<bool> _isLive;
    private readonly LocalizationController _localization;
    private readonly string _prefix;
    private readonly TableProjection<TRow> _projection;
    private readonly Action<ItemTableContextRequestedEventArgs<TRow>> _raise;
    private readonly GridView _view;

    /// <summary>Creates the menu of one binding; it listens once attached.</summary>
    /// <param name="view">The rows' item view.</param>
    /// <param name="projection">The shown rows.</param>
    /// <param name="columns">The shown columns in display order.</param>
    /// <param name="localization">The window's localization.</param>
    /// <param name="prefix">The table's automation identity.</param>
    /// <param name="isLive">Whether the binding is still the table's.</param>
    /// <param name="copiesCells">Whether the menu offers Copy: in List mode, where cells show.</param>
    /// <param name="raise">Asks the application for its entries for a row.</param>
    internal ItemTableCopy(GridView view, TableProjection<TRow> projection,
        Func<IReadOnlyList<TableColumn<TRow>>> columns, LocalizationController localization, string prefix,
        Func<bool> isLive, Func<bool> copiesCells, Action<ItemTableContextRequestedEventArgs<TRow>> raise)
    {
        _view = view;
        _projection = projection;
        _columns = columns;
        _localization = localization;
        _prefix = prefix;
        _isLive = isLive;
        _copiesCells = copiesCells;
        _raise = raise;
    }

    /// <summary>Starts answering context gestures on the rows.</summary>
    internal void Attach() => _view.ContextRequested += View_ContextRequested;

    /// <summary>Stops answering context gestures.</summary>
    internal void Detach() => _view.ContextRequested -= View_ContextRequested;

    /// <summary>The column under a point of a row: its padding, column widths and spacing, in either reading direction.</summary>
    /// <param name="row">The row template root.</param>
    /// <param name="point">The point, relative to the row.</param>
    /// <returns>The column index, or -1 for a row without columns.</returns>
    private static int ColumnAt(Grid row, Point point)
    {
        var definitions = row.ColumnDefinitions;
        if (definitions.Count == 0)
        {
            return -1;
        }

        var x = Math.Max(0, row.FlowDirection == FlowDirection.RightToLeft
            ? row.ActualWidth - row.Padding.Right - point.X
            : point.X - row.Padding.Left);
        var edge = 0d;
        for (var index = 0; index < definitions.Count; index++)
        {
            edge += definitions[index].ActualWidth;
            if (x <= edge)
            {
                return index;
            }

            edge += row.ColumnSpacing;
        }

        return definitions.Count - 1;
    }

    /// <summary>
    ///     A cell's text to copy: the column's text for the row (a status's caption), or null for a check or icon column
    ///     or an empty cell.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="item">The application's row.</param>
    private static string? TextOf(TableColumn<TRow> column, TRow item)
    {
        if (column.Kind is TableColumnKind.Check or TableColumnKind.Icon)
        {
            return null;
        }

        var text = column.GetText(item);
        return text.Length > 0 ? text : null;
    }

    /// <summary>Places text on the system clipboard.</summary>
    /// <param name="value">The text captured when the menu opened.</param>
    private static void CopyText(string value)
    {
        var package = new DataPackage();
        package.SetText(value);
        Clipboard.SetContent(package);
    }

    /// <summary>Orders one gesture's menu: the application's entries, then a separator and the table's Copy.</summary>
    /// <param name="commands">The application's entries, in the order they were added.</param>
    /// <param name="copy">The cell Copy or the keyboard Copy submenu, or null when nothing can be copied.</param>
    /// <returns>The entries to show; empty when neither the application nor the table offers one.</returns>
    /// <exception cref="InvalidOperationException">A handler added a null entry.</exception>
    private static List<MenuFlyoutItemBase> Compose(IList<MenuFlyoutItemBase> commands, MenuFlyoutItemBase? copy)
    {
        var entries = new List<MenuFlyoutItemBase>(commands.Count + 2);
        foreach (var command in commands)
        {
            if (command is null)
            {
                throw new InvalidOperationException("ContextRequested handlers must add non-null items.");
            }

            entries.Add(command);
        }

        if (copy is not null)
        {
            if (entries.Count > 0)
            {
                entries.Add(new MenuFlyoutSeparator());
            }

            entries.Add(copy);
        }

        return entries;
    }

    /// <summary>Asks the application for its entries for a gesture on a current row, then shows the one menu.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The pointer, touch or keyboard gesture.</param>
    private void View_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (args.Handled || !_isLive() || _projection.IsUpdating || !TryResolve(args, out var container, out var row))
        {
            return;
        }

        var request = new ItemTableContextRequestedEventArgs<TRow>(row.Item, !args.TryGetPosition(_view, out _));
        _raise(request);
        // Handlers may end the binding or change the rows before the menu is composed.
        if (!IsCurrent(container, row))
        {
            return;
        }

        var entries = Compose(request.Items, _copiesCells() ? Create(args, container, row) : null);
        if (entries.Count == 0)
        {
            return;
        }

        var flyout = new MenuFlyout();
        foreach (var entry in entries)
        {
            flyout.Items.Add(entry);
        }

        var options = new FlyoutShowOptions { ShowMode = FlyoutShowMode.Transient };
        if (args.TryGetPosition(container, out var position))
        {
            options.Position = position;
        }

        flyout.ShowAt(container, options);
        args.Handled = true;
    }

    /// <summary>
    ///     Finds the current row a gesture is for: the row under the pointer, or for a key on the item view itself the
    ///     focused row, else the selected one. A gesture inside a text box or selectable text keeps its own menu, and a
    ///     section header has none, as the gallery's group header has none.
    /// </summary>
    /// <param name="args">The gesture.</param>
    /// <param name="container">The row's container.</param>
    /// <param name="row">The shown row.</param>
    /// <returns>Whether a current row was found.</returns>
    private bool TryResolve(ContextRequestedEventArgs args, [NotNullWhen(true)] out GridViewItem? container,
        [NotNullWhen(true)] out TableRow<TRow>? row)
    {
        container = null;
        row = null;
        if (args.OriginalSource is not DependencyObject source)
        {
            return false;
        }

        var target = source;
        if (!args.TryGetPosition(_view, out _) && ReferenceEquals(source, _view))
        {
            target = _view.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as DependencyObject : null;
            if (target is null || ReferenceEquals(target, _view))
            {
                target = _view.SelectedItem is { } selected ? _view.ContainerFromItem(selected) : null;
            }
        }

        GridViewItem? found = null;
        for (var current = target; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is TextBox or RichEditBox or PasswordBox or TextBlock { IsTextSelectionEnabled: true })
            {
                return false;
            }

            if (current is GridViewItem item)
            {
                found = item;
                break;
            }

            if (ReferenceEquals(current, _view))
            {
                return false;
            }
        }

        if (found is not { IsLoaded: true } || _view.ItemFromContainer(found) is not TableRow<TRow> shown ||
            _projection.IndexOf(shown) < 0 ||
            ItemTableTreeCells<TRow>.IsSectionHeader(_projection.Options.Expansion, shown))
        {
            return false;
        }

        container = found;
        row = shown;
        return true;
    }

    /// <summary>
    ///     The Copy entry for a gesture: for a pointer, Copy of the cell under it; for a key, a Copy submenu of every
    ///     shown column with text, each entry named by its column's caption and holding the value in its help text.
    /// </summary>
    /// <param name="args">The gesture.</param>
    /// <param name="container">The row's container.</param>
    /// <param name="row">The shown row.</param>
    /// <returns>The entry, or null when nothing can be copied.</returns>
    private MenuFlyoutItemBase? Create(ContextRequestedEventArgs args, GridViewItem container, TableRow<TRow> row)
    {
        var columns = _columns();
        if (args.TryGetPosition(_view, out _))
        {
            if (container.ContentTemplateRoot is not Grid grid || !args.TryGetPosition(grid, out var point))
            {
                return null;
            }

            var index = ColumnAt(grid, point);
            return index >= 0 && index < columns.Count && TextOf(columns[index], row.Item) is { } value
                ? CopyItem(value, container, row)
                : null;
        }

        var menu = new MenuFlyoutSubItem();
        _localization.Bind(menu, MenuFlyoutSubItem.TextProperty, "Table.Copy");
        AutomationProperties.SetAutomationId(menu, _prefix + ".Copy.Columns");
        foreach (var column in columns)
        {
            if (TextOf(column, row.Item) is not { } value)
            {
                continue;
            }

            var entry = new MenuFlyoutItem();
            _localization.Bind(entry, MenuFlyoutItem.TextProperty, column.CaptionKey);
            AutomationProperties.SetAutomationId(entry, $"{_prefix}.Copy.{column.Id}");
            AutomationProperties.SetHelpText(entry, value);
            entry.Click += (_, _) =>
            {
                if (IsCurrent(container, row))
                {
                    CopyText(value);
                }
            };
            menu.Items.Add(entry);
        }

        return menu.Items.Count == 0 ? null : menu;
    }

    /// <summary>The one Copy entry for a pointer on a cell.</summary>
    /// <param name="value">The cell's text.</param>
    /// <param name="container">The row's container.</param>
    /// <param name="row">The shown row.</param>
    private MenuFlyoutItem CopyItem(string value, GridViewItem container, TableRow<TRow> row)
    {
        var item = new MenuFlyoutItem();
        _localization.Bind(item, MenuFlyoutItem.TextProperty, "Table.Copy");
        AutomationProperties.SetAutomationId(item, _prefix + ".Copy");
        AutomationProperties.SetHelpText(item, value);
        item.Click += (_, _) =>
        {
            if (IsCurrent(container, row))
            {
                CopyText(value);
            }
        };
        return item;
    }

    /// <summary>Whether the binding is live and the container still holds the same shown row.</summary>
    /// <param name="container">The container captured when the menu opened.</param>
    /// <param name="row">The row captured with it.</param>
    private bool IsCurrent(GridViewItem container, TableRow<TRow> row)
    {
        return _isLive() && !_projection.IsUpdating && container.IsLoaded &&
               ReferenceEquals(_view.ItemFromContainer(container), row) && _projection.IndexOf(row) >= 0;
    }
}
