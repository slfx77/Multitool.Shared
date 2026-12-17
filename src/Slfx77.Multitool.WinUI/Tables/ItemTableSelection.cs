// SPDX-License-Identifier: 0BSD

using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The table's selection and activation. The selected row is the application's row object, kept by reference across
///     sorting, filtering and refreshes: a row a filter hides stays selected and is selected again when it shows, and a
///     row the source no longer has is unselected with a notification. A double-click, double-tap or Enter on a row
///     activates it, except on a check or button inside the row, which keeps its own gesture. A section header of a
///     list in sections is not an item, as the gallery's group header is not: the user never selects or activates it.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     The native selection follows the projection's publications without notifying; only a user's choice, or the
///     loss of a row the source dropped, raises the selection notification. Setting the selection from code raises
///     nothing. With <see cref="TableSelection.None" /> no row is selected and activation still works. Use on the UI
///     thread.
/// </remarks>
internal sealed class ItemTableSelection<TRow> where TRow : class
{
    private readonly Action<TRow> _activated;
    private readonly Action<TRow?> _changed;
    private readonly Func<bool> _hasActivationHandlers;
    private readonly Func<TRow, bool> _isKnown;
    private readonly TableSelection _mode;
    private readonly TableProjection<TRow> _projection;
    private readonly GridView _view;
    private bool _restoring;

    /// <summary>Creates the selection of one binding; it listens once attached.</summary>
    /// <param name="view">The rows' item view.</param>
    /// <param name="projection">The shown rows.</param>
    /// <param name="mode">Whether rows can be selected.</param>
    /// <param name="isKnown">Whether the source still has a row, shown or hidden.</param>
    /// <param name="changed">Reports a selection the user made, or one the source dropped.</param>
    /// <param name="hasActivationHandlers">Whether anyone listens for activation; otherwise the gestures pass on.</param>
    /// <param name="activated">Reports an activated row.</param>
    internal ItemTableSelection(GridView view, TableProjection<TRow> projection, TableSelection mode,
        Func<TRow, bool> isKnown, Action<TRow?> changed, Func<bool> hasActivationHandlers, Action<TRow> activated)
    {
        _view = view;
        _projection = projection;
        _mode = mode;
        _isKnown = isKnown;
        _changed = changed;
        _hasActivationHandlers = hasActivationHandlers;
        _activated = activated;
    }

    /// <summary>The selected row, including one a filter hides, or null.</summary>
    internal TRow? Selected { get; private set; }

    /// <summary>Sets the selection mode and starts following the item view.</summary>
    internal void Attach()
    {
        _view.SelectionMode = _mode == TableSelection.None ? ListViewSelectionMode.None : ListViewSelectionMode.Single;
        _view.SelectionChanged += View_SelectionChanged;
        _view.DoubleTapped += View_DoubleTapped;
        _view.KeyDown += View_KeyDown;
    }

    /// <summary>Stops following the item view and returns it to the gallery's single selection.</summary>
    internal void Detach()
    {
        _view.SelectionChanged -= View_SelectionChanged;
        _view.DoubleTapped -= View_DoubleTapped;
        _view.KeyDown -= View_KeyDown;
        Guard(() => _view.SelectionMode = ListViewSelectionMode.Single);
    }

    /// <summary>Runs a change of the item view whose selection notifications are the table's own, not the user's.</summary>
    /// <param name="change">The change.</param>
    internal void Guard(Action change)
    {
        var previous = _restoring;
        _restoring = true;
        try
        {
            change();
        }
        finally
        {
            _restoring = previous;
        }
    }

    /// <summary>Selects a row from code, or clears the selection; nothing is notified.</summary>
    /// <param name="item">The row, or null.</param>
    internal void Select(TRow? item)
    {
        Selected = _mode == TableSelection.None ? null : item;
        ShowNative();
    }

    /// <summary>
    ///     After a publication: selects the selected row natively again when it is shown, or unselects it with a
    ///     notification when the source no longer has it.
    /// </summary>
    internal void Restore()
    {
        if (Selected is { } item && _projection.IndexOfItem(item) < 0 && !_isKnown(item))
        {
            Selected = null;
            ShowNative();
            _changed(null);
            return;
        }

        ShowNative();
    }

    /// <summary>Shows the selected row as the native selection, or none while it is hidden.</summary>
    private void ShowNative()
    {
        if (_mode == TableSelection.None)
        {
            return;
        }

        var index = Selected is { } item ? _projection.IndexOfItem(item) : -1;
        var row = index >= 0 ? _projection.RowAt(index) : null;
        if (!ReferenceEquals(_view.SelectedItem, row))
        {
            Guard(() => _view.SelectedItem = row);
        }
    }

    /// <summary>Whether a shown row is a section header, which the user never selects or activates.</summary>
    /// <param name="row">The shown row, or null.</param>
    private bool IsSectionHeader(TableRow<TRow>? row) =>
        ItemTableTreeCells<TRow>.IsSectionHeader(_projection.Options.Expansion, row);

    /// <summary>
    ///     Takes the user's choice of row; the native clearing of a hidden row is not a choice, and moving onto a section
    ///     header leaves the selection where it was.
    /// </summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">Unused: the view's selected item is read.</param>
    private void View_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_restoring || _projection.IsUpdating || _mode == TableSelection.None)
        {
            return;
        }

        var row = _view.SelectedItem as TableRow<TRow>;
        if (IsSectionHeader(row))
        {
            ShowNative();
            return;
        }

        if (row is null && Selected is { } hidden && _projection.IndexOfItem(hidden) < 0)
        {
            return;
        }

        var item = row?.Item;
        if (ReferenceEquals(item, Selected))
        {
            return;
        }

        Selected = item;
        _changed(item);
    }

    /// <summary>Activates the row under a double-click or double-tap.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The gesture, handled when a row is activated.</param>
    private void View_DoubleTapped(object sender, DoubleTappedRoutedEventArgs args)
    {
        if (args.Handled || !_hasActivationHandlers() || FindRow(args.OriginalSource as DependencyObject) is not { } row)
        {
            return;
        }

        args.Handled = true;
        _activated(row.Item);
    }

    /// <summary>Activates the focused row on Enter.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The key, handled when a row is activated.</param>
    private void View_KeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Handled || args.Key != VirtualKey.Enter || !_hasActivationHandlers() ||
            args.OriginalSource is not GridViewItem container ||
            _view.ItemFromContainer(container) is not TableRow<TRow> row || _projection.IndexOf(row) < 0 ||
            IsSectionHeader(row))
        {
            return;
        }

        args.Handled = true;
        _activated(row.Item);
    }

    /// <summary>
    ///     The shown row whose container holds a gesture's source, unless a check or button inside it does or the row
    ///     is a section header.
    /// </summary>
    /// <param name="source">The gesture's original source.</param>
    private TableRow<TRow>? FindRow(DependencyObject? source)
    {
        for (var current = source; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            switch (current)
            {
                case ButtonBase:
                    return null;
                case GridViewItem container:
                    return _view.ItemFromContainer(container) is TableRow<TRow> row && _projection.IndexOf(row) >= 0 &&
                           !IsSectionHeader(row)
                        ? row
                        : null;
            }

            if (ReferenceEquals(current, _view))
            {
                return null;
            }
        }

        return null;
    }
}
