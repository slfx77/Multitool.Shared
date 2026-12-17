// SPDX-License-Identifier: 0BSD
// Owned NMT and BMT adaptation; see NOTICE.md in this folder for source provenance.

using CommunityToolkit.WinUI.Controls;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The header's column geometry: one header column per shown table column, one resize handle between neighbours,
///     the fit-to-contents rule, and the widths the user chose by dragging or fitting, kept by column identity so a
///     column set that changes with the source or scope keeps them, as BMT's Details list does. A star column's width
///     is not kept: it takes its share again with the next column set, as BMT's Name column does.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     Lifted from Shared <c>TableState</c> (splitters and fit, TableState.cs:361-491; minimum widths, :911-927). Unlike
///     that behavior, which created its handles once per mount, the geometry is rebuilt for each column set without a
///     remount, and a hidden column leaves the header instead of collapsing to zero width. A check column has a fixed
///     width and no resize handle of its own, as OTV's catalog check column is held at 40 DIPs and BMT's check box
///     has no handle. The user's choices go to the table's kept view as they are made, and a kept view's widths come
///     back through <see cref="Restore" />. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableColumns<TRow> where TRow : class
{
    private const double CellFitPadding = 8;

    /// <summary>A check column's width when it sets none: the 32-DIP box and the 8-DIP cell gap, OTV's 40 DIPs.</summary>
    private const double CheckColumnWidth = 28;

    private const double SplitterWidth = 8;

    private readonly List<(ColumnDefinition Definition, DependencyProperty Property, long Token)> _callbacks = [];
    private readonly Dictionary<string, GridLength> _chosen = new(StringComparer.Ordinal);
    private readonly Dictionary<ColumnDefinition, double> _automaticWidths = [];
    private readonly Grid _header;
    private readonly LocalizationController _localization;
    private readonly bool _sharesWidth;
    private readonly List<GridSplitter> _splitters = [];
    private readonly Action<string, double?> _widthChosen;
    private TableColumn<TRow>[] _columns = [];
    private bool _quiet;

    /// <summary>Starts with no columns.</summary>
    /// <param name="header">The header strip whose column definitions this owns.</param>
    /// <param name="localization">The window's localization, for the handles' tooltips and names.</param>
    /// <param name="widthChosen">
    ///     Told of each width the user chose, by column identity: the width in DIPs, or null for a column that now takes
    ///     a share of the remaining width.
    /// </param>
    /// <param name="sharesWidth">Whether columns fitted to their contents share the remaining width (<see cref="TableOptions.SharesWidth" />).</param>
    internal ItemTableColumns(Grid header, LocalizationController localization, Action<string, double?> widthChosen, bool sharesWidth)
    {
        _sharesWidth = sharesWidth;
        _header = header;
        _localization = localization;
        _widthChosen = widthChosen;
    }

    /// <summary>Raised after a header column's width, minimum or maximum changed; the rows follow.</summary>
    internal event EventHandler? Changed;

    /// <summary>Raised when a resize handle is double-tapped, with the index of the column to its left.</summary>
    internal event EventHandler<int>? FitRequested;

    /// <summary>
    ///     Lays the header out for a column set: a check column at its fixed width; any other at the width the user
    ///     chose, else its own width, with its minimum; and a resize handle on the right edge of every column but the
    ///     last and the check column.
    /// </summary>
    /// <param name="shown">The shown columns in display order.</param>
    /// <param name="prefix">The table's automation identity.</param>
    internal void Apply(IReadOnlyList<TableColumn<TRow>> shown, string prefix)
    {
        Stop();
        _quiet = true;
        bool sharesOwnWidths = _sharesWidth && !shown.Any(static column => column.Star);
        try
        {
            _header.ColumnDefinitions.Clear();
            foreach (var column in shown)
            {
                var definition = Definition(column);
                if (sharesOwnWidths && column.Kind != TableColumnKind.Check && !double.IsNaN(column.Width) && !_chosen.ContainsKey(column.Id))
                {
                    // Its own width stays the column's part of the scroll extent.
                    _automaticWidths[definition] = column.Width;
                    definition.Width = new GridLength(column.Width, GridUnitType.Star);
                }

                _header.ColumnDefinitions.Add(definition);
            }
        }
        finally
        {
            _quiet = false;
        }

        _columns = shown.ToArray();
        foreach (var definition in _header.ColumnDefinitions)
        {
            Observe(definition, ColumnDefinition.WidthProperty, Width_Changed);
            Observe(definition, ColumnDefinition.MinWidthProperty, Bounds_Changed);
            Observe(definition, ColumnDefinition.MaxWidthProperty, Bounds_Changed);
        }

        for (var index = 0; index < _columns.Length - 1; index++)
        {
            if (!IsFixed(index))
            {
                AddSplitter(index, _columns[index], prefix);
            }
        }
    }

    /// <summary>The indices of the columns still sized to their header, which the table fits once rows are shown.</summary>
    /// <returns>The indices in display order.</returns>
    internal IReadOnlyList<int> AutoColumns()
    {
        var indices = new List<int>();
        for (var index = 0; index < _header.ColumnDefinitions.Count; index++)
        {
            if (_header.ColumnDefinitions[index].Width.IsAuto)
            {
                indices.Add(index);
            }
        }

        return indices;
    }

    /// <summary>
    ///     The narrowest the cells can be: fixed widths, laid-out automatic widths and the minimum of star columns, with
    ///     the spacing between columns. The gallery scrolls the table sideways below it.
    /// </summary>
    /// <returns>The width in DIPs.</returns>
    internal double MinimumExtent()
    {
        var definitions = _header.ColumnDefinitions;
        var minimum = 0d;
        foreach (var definition in definitions)
        {
            var width = MinimumWidth(definition);
            // Fitting the last column can make a previously fitted column absorb spare width.
            // Keep its measured width in the scroll extent without locking the user's resize handle.
            if (definition.Width.IsStar && _automaticWidths.TryGetValue(definition, out var measured))
            {
                width = Math.Max(width, Math.Min(measured, definition.MaxWidth));
            }

            minimum += width;
        }

        return minimum + _header.ColumnSpacing * Math.Max(0, definitions.Count - 1);
    }

    /// <summary>
    ///     Fits a column to its widest content plus padding, at least its minimum. A star column elsewhere absorbs the
    ///     change; without one the last column (or the first, when fitting the last) becomes the star column, so the
    ///     table stays responsive when its window is resized. A check column keeps its fixed width and never absorbs.
    /// </summary>
    /// <param name="index">The header column.</param>
    /// <param name="contentWidth">
    ///     The widest content: the header cell, the realized cells and, when the table measures them, the text of every
    ///     shown row.
    /// </param>
    /// <param name="remember">Whether the fitted width is kept as the user's choice for later column sets.</param>
    internal void Fit(int index, double contentWidth, bool remember)
    {
        var definitions = _header.ColumnDefinitions;
        if (index < 0 || index >= definitions.Count || contentWidth <= 0 || IsFixed(index))
        {
            return;
        }

        var fluidIndex = FluidColumn(index);
        var column = definitions[index];
        var previous = _quiet;
        _quiet = !remember;
        try
        {
            column.Width = new GridLength(Math.Max(Math.Max(0, column.MinWidth), Math.Ceiling(contentWidth + CellFitPadding)),
                GridUnitType.Pixel);
            if (!remember)
            {
                _automaticWidths[column] = column.Width.Value;
                if (_sharesWidth)
                {
                    // The measured width stays the column's part of the scroll extent.
                    column.Width = new GridLength(column.Width.Value, GridUnitType.Star);
                    return;
                }
            }

            if (fluidIndex >= 0 && !definitions[fluidIndex].Width.IsStar)
            {
                definitions[fluidIndex].Width = new GridLength(1, GridUnitType.Star);
            }
        }
        finally
        {
            _quiet = previous;
        }
    }

    /// <summary>
    ///     Takes the widths a kept view holds as the user's choices, except for a column the user sized since the table
    ///     was bound, and gives the shown columns theirs at once. A star or check column keeps its own width.
    /// </summary>
    /// <param name="widths">The kept widths in DIPs by column identity, shown columns or not.</param>
    internal void Restore(IReadOnlyDictionary<string, double> widths)
    {
        foreach (var (id, width) in widths)
        {
            _chosen.TryAdd(id, new GridLength(width, GridUnitType.Pixel));
        }

        var previous = _quiet;
        _quiet = true;
        try
        {
            for (var index = 0; index < _columns.Length && index < _header.ColumnDefinitions.Count; index++)
            {
                var column = _columns[index];
                var definition = _header.ColumnDefinitions[index];
                if (!column.Star && !IsFixed(index) && _chosen.TryGetValue(column.Id, out var chosen) &&
                    !definition.Width.Equals(chosen))
                {
                    definition.Width = chosen;
                }
            }
        }
        finally
        {
            _quiet = previous;
        }
    }

    /// <summary>Removes the handles and stops observing the header columns; the chosen widths are kept.</summary>
    internal void Stop()
    {
        foreach (var (definition, property, token) in _callbacks)
        {
            definition.UnregisterPropertyChangedCallback(property, token);
        }

        _callbacks.Clear();
        _automaticWidths.Clear();
        foreach (var splitter in _splitters)
        {
            splitter.DoubleTapped -= Splitter_DoubleTapped;
            _header.Children.Remove(splitter);
        }

        _splitters.Clear();
    }

    /// <summary>
    ///     A table column's header column: a check column held at its own width (or 28 DIPs); a star column at its own
    ///     share; any other at the width the user chose, else its own, with its minimum.
    /// </summary>
    /// <param name="column">A shown table column.</param>
    private ColumnDefinition Definition(TableColumn<TRow> column)
    {
        if (column.Kind == TableColumnKind.Check)
        {
            var width = column.Star || double.IsNaN(column.Width) ? CheckColumnWidth : column.Width;
            return new ColumnDefinition
            {
                Width = new GridLength(width, GridUnitType.Pixel),
                MinWidth = width,
                MaxWidth = width
            };
        }

        return new ColumnDefinition
        {
            Width = !column.Star && _chosen.TryGetValue(column.Id, out var chosen) ? chosen : Initial(column),
            MinWidth = column.MinWidth
        };
    }

    /// <summary>Whether a header column has a fixed width: a check column.</summary>
    /// <param name="index">The header column.</param>
    private bool IsFixed(int index) =>
        index >= 0 && index < _columns.Length && _columns[index].Kind == TableColumnKind.Check;

    /// <summary>
    ///     The column that absorbs a fit: another star column, else the last column (the first when fitting the last)
    ///     that is not a check column; -1 when no other column can.
    /// </summary>
    /// <param name="index">The fitted header column.</param>
    private int FluidColumn(int index)
    {
        var definitions = _header.ColumnDefinitions;
        for (var other = 0; other < definitions.Count; other++)
        {
            if (other != index && definitions[other].Width.IsStar)
            {
                return other;
            }
        }

        var fromLast = index != definitions.Count - 1;
        for (var step = 0; step < definitions.Count; step++)
        {
            var other = fromLast ? definitions.Count - 1 - step : step;
            if (other != index && !IsFixed(other))
            {
                return other;
            }
        }

        return -1;
    }

    /// <summary>A column's own width: its star share, its fixed width, or sized to its header until it is fitted.</summary>
    /// <param name="column">A table column.</param>
    private static GridLength Initial(TableColumn<TRow> column)
    {
        if (column.Star)
        {
            return new GridLength(double.IsNaN(column.Width) ? 1 : column.Width, GridUnitType.Star);
        }

        return double.IsNaN(column.Width) ? GridLength.Auto : new GridLength(column.Width, GridUnitType.Pixel);
    }

    /// <summary>The narrowest a header column can be: its fixed or laid-out automatic width, within its bounds.</summary>
    /// <param name="column">A header column.</param>
    private static double MinimumWidth(ColumnDefinition column)
    {
        var width = column.MinWidth;
        if (column.Width.IsAbsolute)
        {
            width = column.Width.Value;
        }
        else if (column.Width.IsAuto)
        {
            width = column.ActualWidth;
        }

        return Math.Max(column.MinWidth, Math.Min(column.MaxWidth, width));
    }

    /// <summary>Adds the keyboard-focusable resize handle on a column's right edge.</summary>
    /// <param name="index">The column to the handle's left.</param>
    /// <param name="column">That column.</param>
    /// <param name="prefix">The table's automation identity.</param>
    private void AddSplitter(int index, TableColumn<TRow> column, string prefix)
    {
        var splitter = new GridSplitter
        {
            Width = SplitterWidth,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Stretch,
            ResizeDirection = GridSplitter.GridResizeDirection.Columns,
            ResizeBehavior = GridSplitter.GridResizeBehavior.CurrentAndNext,
            Background = new SolidColorBrush(Colors.Transparent),
            IsTabStop = true,
            IsDoubleTapEnabled = true
        };
        Grid.SetColumn(splitter, index);
        Canvas.SetZIndex(splitter, 100);
        AutomationProperties.SetAutomationId(splitter, $"{prefix}.Resize.{column.Id}");
        _localization.Bind(splitter, ToolTipService.ToolTipProperty, "Table.ResizeHint");
        _localization.Bind(splitter, AutomationProperties.NameProperty, "Table.ResizeColumn",
            new ResourceArgument(column.CaptionKey));
        _localization.Bind(splitter, AutomationProperties.HelpTextProperty, "Table.ResizeHelp");
        splitter.DoubleTapped += Splitter_DoubleTapped;
        _header.Children.Add(splitter);
        _splitters.Add(splitter);
    }

    /// <summary>Follows one property of a header column until <see cref="Stop" />.</summary>
    /// <param name="definition">The header column.</param>
    /// <param name="property">Its width, minimum or maximum.</param>
    /// <param name="callback">The handler.</param>
    private void Observe(ColumnDefinition definition, DependencyProperty property,
        DependencyPropertyChangedCallback callback)
    {
        _callbacks.Add((definition, property, definition.RegisterPropertyChangedCallback(property, callback)));
    }

    /// <summary>
    ///     Keeps a dragged or fitted width as the user's choice, except a star column's, tells the kept view, and lets the
    ///     rows follow.
    /// </summary>
    /// <param name="sender">The header column.</param>
    /// <param name="property">Its width property.</param>
    private void Width_Changed(DependencyObject sender, DependencyProperty property)
    {
        if (!_quiet && sender is ColumnDefinition { Width: { IsStar: true } shared } divided && _sharesWidth)
        {
            // A drag between two sharing columns rewrites the share of every one. Only those two change.
            var index = _header.ColumnDefinitions.IndexOf(divided);
            if (index >= 0 && index < _columns.Length && !_columns[index].Star && Math.Abs(shared.Value - divided.ActualWidth) >= .5)
            {
                _automaticWidths[divided] = shared.Value;
                _chosen[_columns[index].Id] = new GridLength(shared.Value, GridUnitType.Pixel);
                _widthChosen(_columns[index].Id, shared.Value);
            }
        }
        else if (!_quiet && sender is ColumnDefinition definition)
        {
            _automaticWidths.Remove(definition);
            var index = _header.ColumnDefinitions.IndexOf(definition);
            if (index >= 0 && index < _columns.Length && !_columns[index].Star)
            {
                var width = definition.Width;
                _chosen[_columns[index].Id] = width;
                _widthChosen(_columns[index].Id, width.IsAbsolute ? width.Value : null);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Lets the rows follow a changed minimum or maximum.</summary>
    /// <param name="sender">The header column.</param>
    /// <param name="property">Its minimum or maximum property.</param>
    private void Bounds_Changed(DependencyObject sender, DependencyProperty property)
    {
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Asks for the column left of a double-tapped handle to be fitted.</summary>
    /// <param name="sender">The handle.</param>
    /// <param name="args">The gesture, handled here.</param>
    private void Splitter_DoubleTapped(object sender, DoubleTappedRoutedEventArgs args)
    {
        if (sender is not GridSplitter splitter)
        {
            return;
        }

        var index = Grid.GetColumn(splitter);
        if (index < 0 || index >= _header.ColumnDefinitions.Count - 1)
        {
            return;
        }

        args.Handled = true;
        FitRequested?.Invoke(this, index);
    }
}
