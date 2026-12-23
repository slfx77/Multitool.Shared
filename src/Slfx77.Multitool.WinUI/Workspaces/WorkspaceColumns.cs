// SPDX-License-Identifier: 0BSD
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Layout;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Styles;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The page frame of every workspace: an optional list, the main pane and an optional side panel.</summary>
/// <remarks>
///     Panes meet at one-pixel dividers that resize them. When the window gets too narrow the pane that was opened
///     longest ago folds, so the main pane keeps its minimum width. A side pane whose Visibility is Collapsed takes no
///     room and has no divider until it is shown again.
/// </remarks>
public sealed partial class WorkspaceColumns : UserControl, IDisposable
{
    private readonly Grid _grid = new();
    private readonly ColumnDefinition _listColumn;
    private readonly ColumnDefinition _mainColumn;
    private readonly ColumnDefinition _panelColumn;
    private readonly ColumnDefinition _listRule;
    private readonly ColumnDefinition _panelRule;
    private readonly GridSplitter _listSplitter = new();
    private readonly GridSplitter _panelSplitter = new();
    private readonly WorkspaceColumnSizes _sizes;
    private PanelWidthClamp? _clamp;
    private GridLength _listWidth;
    private GridLength _panelWidth;
    private bool _listSized;
    private bool _panelSized;
    private WorkspacePane? _lastOpened;
    private readonly RowDefinition _ruleRow = new() { Height = new GridLength(0) };
    private readonly RowDefinition _panelRow = new() { Height = new GridLength(0) };
    private bool _stacked;
    private bool _disposed;
    private readonly List<(WorkspacePane Pane, long Token)> _shown = [];

    /// <summary>Lays out the panes a page has. A pane left out takes no space and has no divider.</summary>
    /// <param name="list">The pane at the left, or null.</param>
    /// <param name="main">The pane that takes the remaining width.</param>
    /// <param name="panel">The pane at the right, or null.</param>
    /// <param name="sizes">Starting and minimum widths, or null for the common ones.</param>
    public WorkspaceColumns(WorkspacePane? list, UIElement main, WorkspacePane? panel, WorkspaceColumnSizes? sizes = null)
    {
        ArgumentNullException.ThrowIfNull(main);
        _sizes = sizes ?? new WorkspaceColumnSizes();
        List = list;
        Main = main;
        Panel = panel;
        _listWidth = Start(_sizes.List);
        _panelWidth = Start(_sizes.Panel);
        _listColumn = new ColumnDefinition { Width = new GridLength(0) };
        _listRule = new ColumnDefinition { Width = new GridLength(0) };
        _mainColumn = new ColumnDefinition { MinWidth = _sizes.MainMinimum };
        _panelRule = new ColumnDefinition { Width = new GridLength(0) };
        _panelColumn = new ColumnDefinition { Width = new GridLength(0) };
        foreach (var column in new[] { _listColumn, _listRule, _mainColumn, _panelRule, _panelColumn })
        {
            _grid.ColumnDefinitions.Add(column);
        }
        foreach (var row in new[] { new RowDefinition(), _ruleRow, _panelRow })
        {
            _grid.RowDefinitions.Add(row);
        }
        var resources = Application.Current.Resources;
        _listSplitter.Style = (Style)resources["ExploreColumnSplitterStyle"];
        _panelSplitter.Style = (Style)resources["ExploreInspectorSplitterStyle"];
        Add(list, 0);
        Add(_listSplitter, 1);
        Add(main, 2);
        Add(_panelSplitter, 3);
        Add(panel, 4);
        if (list is not null)
        {
            Grid.SetRowSpan(list, 3);
        }
        Grid.SetRowSpan(_listSplitter, 3);
        if (_sizes.PanelBelow is not null)
        {
            var rule = new Border().Paint(Border.BackgroundProperty, "ExploreDividerBrush");
            Grid.SetRow(rule, 1);
            Add(rule, 2);
        }
        foreach (var pane in new[] { list, panel })
        {
            if (pane is not null)
            {
                pane.OpenChanged += OnOpenChanged;
                _shown.Add((pane, pane.RegisterPropertyChangedCallback(VisibilityProperty, OnShownChanged)));
            }
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _grid;
        Arrange();
        if (_sizes.Main is null)
        {
            return;
        }
        _grid.SizeChanged += OnSizeChanged;
        Watch(_listSplitter, sized => _listSized = sized);
        Watch(_panelSplitter, sized => _panelSized = sized);
    }

    /// <summary>The pane at the left, or null when the page has none.</summary>
    public WorkspacePane? List { get; }

    /// <summary>The pane that takes the remaining width.</summary>
    public UIElement Main { get; }

    /// <summary>The pane at the right, or null when the page has none.</summary>
    public WorkspacePane? Panel { get; }

    /// <summary>The divider between the list and the main pane, for a host that names it.</summary>
    internal GridSplitter ListSplitter => _listSplitter;

    /// <summary>The divider between the main pane and the side panel, for a host that names it.</summary>
    internal GridSplitter PanelSplitter => _panelSplitter;

    /// <summary>Whether the side panel takes the remaining width and the main pane stays at its minimum, as for a list of names.</summary>
    public bool FavorsPanel
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }
            field = value;
            Arrange();
        }
    }

    /// <summary>Stops resizing; the panes and their content stay with their owner.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _clamp?.Dispose();
        _grid.SizeChanged -= OnSizeChanged;
        if (List is not null)
        {
            List.OpenChanged -= OnOpenChanged;
        }
        if (Panel is not null)
        {
            Panel.OpenChanged -= OnOpenChanged;
        }
        foreach (var (pane, token) in _shown)
        {
            pane.UnregisterPropertyChangedCallback(VisibilityProperty, token);
        }
        _shown.Clear();
    }

    private void Add(UIElement? element, int column)
    {
        if (element is null)
        {
            return;
        }
        Grid.SetColumn((FrameworkElement)element, column);
        _grid.Children.Add(element);
    }

    /// <summary>The list while it is shown.</summary>
    private WorkspacePane? ShownList => List is { Visibility: Visibility.Visible } ? List : null;

    /// <summary>The panel while it is shown and stands at the side.</summary>
    private WorkspacePane? SidePanel => _stacked || Panel is not { Visibility: Visibility.Visible } ? null : Panel;

    private void OnShownChanged(DependencyObject sender, DependencyProperty property)
    {
        if (!_disposed)
        {
            Arrange();
        }
    }

    private void OnOpenChanged(object? sender, EventArgs args)
    {
        if (_disposed || sender is not WorkspacePane pane)
        {
            return;
        }
        if (!pane.IsOpen)
        {
            if (ReferenceEquals(pane, List))
            {
                _listWidth = _listColumn.Width;
            }
            else if (!FavorsPanel && !_stacked)
            {
                _panelWidth = _panelColumn.Width;
            }
        }
        else
        {
            _lastOpened = pane;
        }
        Arrange();
    }

    private void Arrange()
    {
        Size(ShownList, _listColumn, _listRule, _listSplitter, _listWidth, _sizes.ListMinimum);
        Size(SidePanel, _panelColumn, _panelRule, _panelSplitter, _panelWidth, _sizes.PanelMinimum);
        bool below = _stacked && Panel is { IsOpen: true, Visibility: Visibility.Visible };
        _ruleRow.Height = new GridLength(below ? 1 : 0);
        _panelRow.Height = below ? new GridLength(.6, GridUnitType.Star) : new GridLength(0);
        double width = _grid.ActualWidth;
        _mainColumn.Width = new GridLength(_sizes.Main ?? 1, GridUnitType.Star);
        if (FavorsPanel && SidePanel is { IsOpen: true })
        {
            if (_listColumn.Width.IsStar)
            {
                _listColumn.Width = new GridLength(width > 0 ? _listColumn.ActualWidth : _sizes.List);
            }
            _mainColumn.Width = new GridLength(Math.Clamp(width * 0.3, 336, 420));
            _panelColumn.Width = new GridLength(1, GridUnitType.Star);
        }
        _clamp?.Dispose();
        _clamp = new PanelWidthClamp(_grid, _listColumn, _mainColumn, _panelColumn);
        _clamp.MinimumWidthExceeded += OnTooNarrow;
        FollowWindow();
    }

    /// <summary>A pane's first width: a share that grows with the window when the main pane has one too, or a fixed one.</summary>
    private GridLength Start(double width) => new(width, _sizes.Main is null ? GridUnitType.Pixel : GridUnitType.Star);

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        bool stacked = Panel is not null && _sizes.PanelBelow is { } least && args.NewSize.Width < least;
        if (stacked == _stacked)
        {
            FollowWindow();
            return;
        }
        if (stacked && Panel!.IsOpen)
        {
            _panelWidth = _panelColumn.Width;
        }
        _stacked = stacked;
        Grid.SetRow(Panel!, stacked ? 2 : 0);
        Grid.SetColumn(Panel!, stacked ? 2 : 4);
        Arrange();
    }

    /// <summary>Tells a width the person chose from one that follows the window. A double click on the divider gives it back.</summary>
    private void Watch(GridSplitter splitter, Action<bool> sized)
    {
        splitter.AddHandler(ManipulationDeltaEvent, new ManipulationDeltaEventHandler((_, _) => sized(true)), true);
        splitter.AddHandler(KeyDownEvent, new KeyEventHandler((_, args) =>
        {
            if (args.Key is VirtualKey.Left or VirtualKey.Right)
            {
                sized(true);
            }
        }), true);
        splitter.DoubleTapped += (_, _) =>
        {
            sized(false);
            FollowWindow();
        };
    }

    /// <summary>
    ///     Gives each side pane its share of the window. Star columns can't: where one is held at its minimum the others
    ///     still divide the width it no longer leaves, and the last pane runs past the window.
    /// </summary>
    private void FollowWindow()
    {
        if (_disposed || _sizes.Main is not { } share || _clamp is null)
        {
            return;
        }
        double available = _clamp.AvailableColumnWidth() - _listRule.Width.Value - _panelRule.Width.Value;
        if (available <= 0)
        {
            return;
        }
        var shownList = ShownList;
        double total = (shownList is null ? 0 : _sizes.List) + share + (SidePanel is null ? 0 : _sizes.Panel);
        double list = Wanted(shownList, _listSized, _listWidth, _listColumn, _sizes.List / total, _sizes.ListMinimum, _sizes.ListMaximum);
        double panel = Wanted(SidePanel, _panelSized, _panelWidth, _panelColumn, _sizes.Panel / total, _sizes.PanelMinimum, _sizes.PanelMaximum);
        if (FavorsPanel && SidePanel is { IsOpen: true })
        {
            Follow(shownList, _listColumn, ref _listWidth, list);
            Set(_mainColumn, new GridLength(Math.Clamp(available * .3, 336, 420)));
            return;
        }

        (double listNow, double panelNow) = PaneWidths.Fit(available, _sizes.MainMinimum, (Shown(shownList, list), Least(shownList, _sizes.ListMinimum)),
            (Shown(SidePanel, panel), Least(SidePanel, _sizes.PanelMinimum)));
        Follow(shownList, _listColumn, ref _listWidth, shownList is { IsOpen: true } ? listNow : list);
        Follow(SidePanel, _panelColumn, ref _panelWidth, SidePanel is { IsOpen: true } ? panelNow : panel);
        Set(_mainColumn, new GridLength(1, GridUnitType.Star));

        double Wanted(WorkspacePane? pane, bool sized, GridLength kept, ColumnDefinition column, double part, double minimum, double? maximum)
        {
            if (pane is null)
            {
                return 0;
            }
            var width = pane.IsOpen ? column.Width : kept;
            return sized && width.IsAbsolute ? width.Value : PaneWidths.Share(available, part, minimum, maximum);
        }

        static double Shown(WorkspacePane? pane, double width) => pane is { IsOpen: true } ? width : pane?.FoldedWidth ?? 0;
        static double Least(WorkspacePane? pane, double minimum) => pane is { IsOpen: true } ? minimum : pane?.FoldedWidth ?? 0;
    }

    private static void Follow(WorkspacePane? pane, ColumnDefinition column, ref GridLength kept, double width)
    {
        if (pane is null)
        {
            return;
        }
        kept = new GridLength(width);
        if (pane.IsOpen)
        {
            Set(column, kept);
        }
    }

    private static void Set(ColumnDefinition column, GridLength width)
    {
        if (column.Width != width)
        {
            column.Width = width;
        }
    }

    private static void Size(WorkspacePane? pane, ColumnDefinition column, ColumnDefinition rule, GridSplitter splitter,
        GridLength width, double minimum)
    {
        bool open = pane is { IsOpen: true };
        double folded = pane?.FoldedWidth ?? 0;
        bool shown = open || folded > 0;
        column.MinWidth = open ? minimum : folded;
        column.Width = open ? width : new GridLength(folded);
        rule.Width = new GridLength(shown ? 1 : 0);
        splitter.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        splitter.IsEnabled = open;
    }

    private void OnTooNarrow(object? sender, EventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _clamp))
        {
            return;
        }
        bool list = ShownList is { IsOpen: true, CanFold: true }, panel = SidePanel is { IsOpen: true, CanFold: true };
        if (list && (!panel || !ReferenceEquals(_lastOpened, List)))
        {
            List!.IsOpen = false;
        }
        else if (panel)
        {
            Panel!.IsOpen = false;
        }
    }
}
