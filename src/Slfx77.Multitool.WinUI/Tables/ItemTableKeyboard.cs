// SPDX-License-Identifier: 0BSD

using Windows.System;
using Windows.UI.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The table's row keys, read before the item view's own navigation, on the focused row: Space checks or clears it
///     as a click on its box does; Right expands a collapsed row and moves to the first child of an expanded one; Left
///     collapses an expanded row and moves to the parent of any other, as a TreeView's keys do, mirrored in a
///     right-to-left layout; Enter on a section header opens or closes its section, as on the gallery's group header.
///     Moving to a row selects it, as moving with the arrow keys does, unless it is a section header.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     Enter on any other row activates it through <see cref="ItemTableSelection{TRow}" />; the context-menu key and
///     Shift+F10 raise the item view's context request, which <see cref="ItemTableCopy{TRow}" /> answers with the row's
///     menu. A key with a modifier held, a key on a check box or button inside the row, and a key the row has no use
///     for, such as Right on a row that cannot expand, pass on to the item view. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableKeyboard<TRow> where TRow : class
{
    private static readonly VirtualKey[] ModifierKeys =
        [VirtualKey.Shift, VirtualKey.Control, VirtualKey.Menu, VirtualKey.LeftWindows, VirtualKey.RightWindows];

    private readonly ItemTableCheckCells<TRow> _checks;
    private readonly Func<IReadOnlyList<TableColumn<TRow>>> _columns;
    private readonly ItemTableExpansion<TRow> _expansion;
    private readonly TableProjection<TRow> _projection;
    private readonly TableSelection _selection;
    private readonly TableTypeAhead _typeAhead = new();
    private readonly GridView _view;

    /// <summary>Creates the keys of one binding; they listen once attached.</summary>
    /// <param name="view">The rows' item view.</param>
    /// <param name="projection">The shown rows.</param>
    /// <param name="selection">Whether rows can be selected.</param>
    /// <param name="checks">The check cells, which check or clear a row.</param>
    /// <param name="expansion">The expansion commands.</param>
    /// <param name="columns">The columns as shown, whose first text column type-ahead reads.</param>
    internal ItemTableKeyboard(GridView view, TableProjection<TRow> projection, TableSelection selection,
        ItemTableCheckCells<TRow> checks, ItemTableExpansion<TRow> expansion, Func<IReadOnlyList<TableColumn<TRow>>> columns)
    {
        _columns = columns;
        _view = view;
        _projection = projection;
        _selection = selection;
        _checks = checks;
        _expansion = expansion;
    }

    /// <summary>Starts reading the item view's keys.</summary>
    internal void Attach()
    {
        _view.PreviewKeyDown += View_PreviewKeyDown;
        _view.CharacterReceived += View_CharacterReceived;
    }

    /// <summary>Stops reading the item view's keys.</summary>
    internal void Detach()
    {
        _view.PreviewKeyDown -= View_PreviewKeyDown;
        _view.CharacterReceived -= View_CharacterReceived;
    }

    /// <summary>Whether a modifier key is held, which leaves the key to the item view.</summary>
    private static bool HasModifier()
    {
        foreach (var key in ModifierKeys)
        {
            if ((InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Applies Space, Left, Right or Enter to the focused row and keeps the key from the item view when it acted.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The key; only one pressed on a row's own container is read.</param>
    private void View_PreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Handled ||
            args.Key is not (VirtualKey.Space or VirtualKey.Left or VirtualKey.Right or VirtualKey.Enter) ||
            _projection.IsUpdating || args.OriginalSource is not GridViewItem container ||
            _view.ItemFromContainer(container) is not TableRow<TRow> row || _projection.IndexOf(row) < 0 ||
            HasModifier())
        {
            return;
        }

        // A space inside a typed name belongs to type-ahead; only a leading one checks the row.
        if (args.Key == VirtualKey.Space && _typeAhead.IsTyping(Environment.TickCount64))
        {
            return;
        }

        var key = args.Key;
        if (_view.FlowDirection == FlowDirection.RightToLeft && key is (VirtualKey.Left or VirtualKey.Right))
        {
            key = key == VirtualKey.Left ? VirtualKey.Right : VirtualKey.Left;
        }

        args.Handled = key switch
        {
            VirtualKey.Space => _checks.Toggle(row),
            VirtualKey.Enter => Enter(row),
            VirtualKey.Right => Right(row),
            _ => Left(row)
        };
    }

    /// <summary>
    ///     Moves to the next row whose first text column, as shown, starts with the letters typed on a row within a second
    ///     of each other. A character typed into a cell's editor, or into a search or filter box, never reaches it.
    /// </summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The character; only one typed on a row's own container is read.</param>
    private void View_CharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs args)
    {
        var now = Environment.TickCount64;
        if (args.Handled || char.IsControl(args.Character) || (args.Character == ' ' && !_typeAhead.IsTyping(now)) ||
            _projection.IsUpdating || _projection.Options.PageSize > 0 || args.OriginalSource is not GridViewItem container ||
            _view.ItemFromContainer(container) is not TableRow<TRow> row ||
            _columns().FirstOrDefault(column => column.Kind == TableColumnKind.Text) is not { } column)
        {
            return;
        }

        var prefix = _typeAhead.Add(args.Character, now);
        var index = TableTypeAhead.Find(_projection.Count,
            at => _projection.RowAt(at) is { } shown && !IsSectionHeader(shown) ? column.GetText(shown.Item) : null,
            _projection.IndexOf(row), prefix);
        if (index >= 0)
        {
            MoveTo(_projection.RowAt(index));
        }

        args.Handled = true;
    }

    /// <summary>Opens or closes a section header's section; Enter on any other row is left to activation.</summary>
    /// <param name="row">The focused row.</param>
    /// <returns>Whether the key was used.</returns>
    private bool Enter(TableRow<TRow> row)
    {
        if (!IsSectionHeader(row))
        {
            return false;
        }

        return row.IsExpanded ? _expansion.Collapse(row) : _expansion.Expand(row);
    }

    /// <summary>Expands a collapsed row, or moves to the first child an expanded row shows.</summary>
    /// <param name="row">The focused row.</param>
    /// <returns>Whether the key was used.</returns>
    private bool Right(TableRow<TRow> row)
    {
        if (!row.CanExpand)
        {
            return false;
        }

        if (!row.IsExpanded)
        {
            return _expansion.Expand(row);
        }

        var next = _projection.IndexOf(row) + 1;
        if (next < _projection.Count && _projection.RowAt(next) is { } child && child.Depth > row.Depth)
        {
            MoveTo(child);
        }

        return true;
    }

    /// <summary>Collapses an expanded row, or moves to the parent of any other.</summary>
    /// <param name="row">The focused row.</param>
    /// <returns>Whether the key was used.</returns>
    private bool Left(TableRow<TRow> row)
    {
        if (row.IsExpanded)
        {
            return _expansion.Collapse(row);
        }

        if (_projection.ParentOf(row.Item) is not { } parent ||
            _projection.IndexOfItem(parent) is not (>= 0 and var index))
        {
            return false;
        }

        MoveTo(_projection.RowAt(index));
        return true;
    }

    /// <summary>
    ///     Selects a row as moving to it with the arrow keys does, unless it is a section header, brings it into view and
    ///     gives it the focus.
    /// </summary>
    /// <param name="row">A shown row.</param>
    private void MoveTo(TableRow<TRow> row)
    {
        if (_selection == TableSelection.One && !IsSectionHeader(row))
        {
            _view.SelectedItem = row;
        }

        _view.ScrollIntoView(row);
        _view.UpdateLayout();
        if (_view.ContainerFromItem(row) is GridViewItem container)
        {
            _ = container.Focus(FocusState.Keyboard);
        }
    }

    /// <summary>Whether a shown row is a section header, which is not selected and opens on Enter.</summary>
    /// <param name="row">The shown row.</param>
    private bool IsSectionHeader(TableRow<TRow> row) =>
        ItemTableTreeCells<TRow>.IsSectionHeader(_projection.Options.Expansion, row);
}
