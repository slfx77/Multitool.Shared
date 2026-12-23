// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Shared file browser chrome. The application owns the file projection, commands and localized captions.</summary>
public sealed partial class AssetResultsView : UserControl
{
    private readonly Grid _bar = new() { ColumnSpacing = 6 };
    private readonly Grid _selection = new();
    private readonly StackPanel _filters = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _filterLabel = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ContentPresenter _modes = new() { VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Builds a toolbar, location shortcuts, independent check commands, virtualized results and status strip.</summary>
    public AssetResultsView(UIElement viewSelector, FrameworkElement results)
    {
        ArgumentNullException.ThrowIfNull(viewSelector);
        ArgumentNullException.ThrowIfNull(results);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        var body = new Grid();
        foreach (var height in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            body.RowDefinitions.Add(new RowDefinition { Height = height });
        }
        _bar.Style = ResolveStyle("ExploreAssetCommandBarStyle");
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _bar.ColumnDefinitions.Add(new ColumnDefinition());
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var filter = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        // The funnel's baseline sits below the visual center of the adjacent pane glyph.
        var funnel = Icon("\uE71C");
        funnel.Margin = new Thickness(0, 0, 0, 2);
        filter.Children.Add(funnel);
        filter.Children.Add(_filterLabel);
        Filter.Content = filter;
        var pane = new Border
        {
            Width = 15,
            Height = 12,
            CornerRadius = new CornerRadius(2),
            BorderThickness = new Thickness(1),
            BorderBrush = ToggleTree.Foreground,
            Child = new Border
            {
                Width = 4,
                HorizontalAlignment = HorizontalAlignment.Left,
                BorderThickness = new Thickness(0, 0, 1, 0),
                BorderBrush = ToggleTree.Foreground
            }
        };
        pane.VerticalAlignment = VerticalAlignment.Center;
        ToggleTree.Content = pane;
        ToggleTree.Width = 32;
        foreach (var button in new[] { ToggleTree, Filter })
        {
            button.Style = ResolveStyle("SubtleButtonStyle");
            button.Padding = new Thickness(7, 0, 7, 0);
            button.MinWidth = 0;
            button.Height = 32;
            button.VerticalAlignment = VerticalAlignment.Center;
            button.VerticalContentAlignment = VerticalAlignment.Center;
            _filters.Children.Add(button);
        }
        ToggleTree.Loaded += (_, _) =>
        {
            pane.BorderBrush = ToggleTree.Foreground;
            ((Border)pane.Child).BorderBrush = ToggleTree.Foreground;
        };
        _filters.VerticalAlignment = VerticalAlignment.Center;
        _selection.SizeChanged += (_, args) => FitSelection(args.NewSize.Width);
        Recursive.VerticalAlignment = VerticalAlignment.Center;
        Recursive.MinWidth = 0;
        Recursive.Margin = new Thickness(6, 0, 0, 0);
        _filters.Children.Add(Recursive);
        _modes.Content = viewSelector;
        Sort.Style = ResolveStyle("SubtleButtonStyle");
        Sort.Content = Icon("\uE8CB");
        Sort.Width = 32;
        Sort.Height = 32;
        Sort.Padding = new Thickness(0);
        Sort.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(Sort, 2);
        _bar.Children.Add(Sort);
        Grid.SetColumn(_modes, 3);
        _bar.Children.Add(_filters);
        _bar.Children.Add(Search);
        _bar.Children.Add(_modes);
        // The pane's own width: a bar that doesn't fit reports the width it would need.
        SizeChanged += (_, e) => Fit(e.NewSize.Width);
        Recursive.SizeChanged += (_, _) => Fit(ActualWidth);
        body.Children.Add(_bar);

        var folders = new StackPanel { Spacing = 8, Margin = new Thickness(12, 12, 12, 0), Visibility = Shortcuts.Visibility };
        Shortcuts.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => folders.Visibility = Shortcuts.Visibility);
        FoldersHeading.FontSize = 12;
        FoldersHeading.Style = ResolveStyle("BodyStrongTextBlockStyle");
        (FoldersHeading.FontSize, FoldersHeading.LineHeight) = (12, 18);
        folders.Children.Add(FoldersHeading);
        folders.Children.Add(Shortcuts);
        Folders = folders;
        Add(body, folders, 1);

        _selection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _selection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _selection.Margin = new Thickness(12, 5, 12, 5);
        SelectVisible.MinWidth = 0;
        SelectVisible.MinHeight = 32;
        _selection.Children.Add(SelectVisible);
        SelectFolder.HorizontalAlignment = HorizontalAlignment.Right;
        SelectFolder.Padding = new Thickness(0);
        SelectFolder.VerticalAlignment = VerticalAlignment.Center;
        SelectFolder.FontSize = 12;
        _selection.Children.Add(SelectFolder);
        Add(body, _selection, 2);
        Add(body, new Border { Margin = new Thickness(12, 0, 12, 0), Child = results }, 3);
        var status = new Grid { ColumnSpacing = 8 };
        status.ColumnDefinitions.Add(new ColumnDefinition());
        status.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(CheckedStatus, 1);
        status.Children.Add(Status);
        status.Children.Add(CheckedStatus);
        Add(body, new ContentPresenter
        {
            Style = ResolveStyle("ExploreBrowserFooterStyle"),
            Content = status,
            Padding = new Thickness(12, 6, 12, 7),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        }, 4);
        Content = body;
        Fit(550);
    }

    /// <summary>The folder command to pass to AssetBrowserLayout.UseTreeToolbarButton.</summary>
    public Button ToggleTree { get; } = new();
    /// <summary>The filter button. The host supplies its flyout.</summary>
    public Button Filter { get; } = new();
    /// <summary>Controls whether the host includes descendant assets.</summary>
    public CheckBox Recursive { get; } = new();
    /// <summary>Search field for the current location.</summary>
    public TextBox Search { get; } = new() { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
    /// <summary>The entire shortcut section, shown while <see cref="Shortcuts" /> holds a location.</summary>
    public FrameworkElement Folders { get; }
    /// <summary>Localized heading for the shortcut section.</summary>
    public TextBlock FoldersHeading { get; } = new();
    /// <summary>Single-click commands for child folders and containers.</summary>
    public BrowserLocationChips Shortcuts { get; } = new();
    /// <summary>The sort button. The host supplies its flyout, and shows it only where results can be sorted.</summary>
    public Button Sort { get; } = new() { Visibility = Visibility.Collapsed };
    /// <summary>The check state for the currently visible results.</summary>
    public CheckBox SelectVisible { get; } = new();
    /// <summary>Command to include the entire current folder independently of filters.</summary>
    public HyperlinkButton SelectFolder { get; } = new();
    /// <summary>File and location counts at the start of the results footer.</summary>
    public TextBlock Status { get; } = new() { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
    /// <summary>The selection count across locations.</summary>
    public TextBlock CheckedStatus { get; } = new() { FontSize = 12 };

    /// <summary>The visible filter name, retained for accessibility at narrow widths.</summary>
    public string FilterLabel
    {
        get => _filterLabel.Text;
        set
        {
            _filterLabel.Text = value;
            AutomationProperties.SetName(Filter, value);
            ToolTipService.SetToolTip(Filter, value);
        }
    }

    private void Fit(double width)
    {
        if (width <= 0)
        {
            return;
        }
        width -= _bar.Padding.Left + _bar.Padding.Right;
        _filterLabel.Visibility = Visibility.Visible;
        bool narrow = width < 470 || width < 160 + CommandsWidth();
        _bar.RowSpacing = narrow ? 5 : 0;
        Grid.SetRow(Search, narrow ? 1 : 0);
        Grid.SetColumn(Search, narrow ? 0 : 1);
        Grid.SetColumnSpan(Search, narrow ? 4 : 1);
        // Drop the label first, retaining the funnel and its accessible name.
        if (narrow && CommandsWidth() > width)
        {
            _filterLabel.Visibility = Visibility.Collapsed;
        }
        bool tight = narrow && CommandsWidth() > width;
        // Keep search usable even when the size slider and two view buttons need their own line.
        Grid.SetRow(_modes, tight ? 2 : 0);
        Grid.SetColumn(_modes, tight ? 0 : 3);
        Grid.SetColumnSpan(_modes, tight ? 4 : 1);
    }

    private double CommandsWidth()
    {
        double width = _bar.ColumnSpacing * (_bar.ColumnDefinitions.Count - 1);
        foreach (FrameworkElement command in new FrameworkElement[] { _filters, Sort, _modes })
        {
            if (command.Visibility != Visibility.Visible)
            {
                continue;
            }
            command.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            width += command.DesiredSize.Width;
        }
        return width;
    }

    private void FitSelection(double width)
    {
        SelectVisible.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        SelectFolder.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        bool stack = SelectVisible.DesiredSize.Width + SelectFolder.DesiredSize.Width + 8 > width;
        Grid.SetRow(SelectFolder, stack ? 1 : 0);
        SelectFolder.HorizontalAlignment = stack ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    }

    internal static Style ResolveStyle(string key) => (Style)Application.Current.Resources[key];
    internal static FontIcon Icon(string glyph) => new() { Glyph = glyph, FontSize = 14 };
    internal static void Add(Grid grid, FrameworkElement child, int row)
    {
        Grid.SetRow(child, row);
        grid.Children.Add(child);
    }
}

/// <summary>One navigation row above the folder pane, results and preview. Breadcrumbs can scroll independently.</summary>
public sealed partial class AssetLocationBar : UserControl
{
    private readonly TextBlock _note = new() { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly ContentPresenter _commands = new() { VerticalAlignment = VerticalAlignment.Center };

    /// <summary>The parent location command.</summary>
    public Button Up { get; } = new()
    {
        Style = AssetResultsView.ResolveStyle("SubtleButtonStyle"),
        Content = AssetResultsView.Icon("\uE74A"),
        Width = 32,
        Height = 32,
        Padding = new Thickness(0)
    };
    /// <summary>The current breadcrumb and its separators.</summary>
    public StackPanel Path { get; } = new() { Orientation = Orientation.Horizontal, Spacing = 4 };

    /// <summary>A short remark after the path, such as what a tab is narrowed to. Empty, it takes no space.</summary>
    public string Note
    {
        get => _note.Text;
        set
        {
            _note.Text = value;
            _note.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Commands at the bar's end, such as a tab's own Open command; null, the default, shows none.</summary>
    public UIElement? Commands
    {
        get => _commands.Content as UIElement;
        set => _commands.Content = value;
    }

    /// <summary>Shows the steps from the source's root to the open location; every step opens its location. Up is off at the root.</summary>
    /// <remarks>Enable <see cref="Up" /> afterwards where the root itself has a place to return to, such as an opened archive's folder.</remarks>
    /// <param name="steps">The locations, root first.</param>
    /// <param name="name">Reads a location's display name.</param>
    /// <param name="open">Opens a location.</param>
    public void Show<TNode>(IReadOnlyList<TNode> steps, Func<TNode, string> name, Action<TNode> open)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(open);
        Path.Children.Clear();
        Path.Spacing = 0;
        Up.IsEnabled = steps.Count > 1;
        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            if (i > 0)
            {
                var arrow = AssetResultsView.Icon("\uE76C");
                (arrow.FontSize, arrow.Width) = (12, 28);
                Path.Children.Add(arrow);
            }
            var button = new Button
            {
                Content = name(step),
                Style = AssetResultsView.ResolveStyle("SubtleButtonStyle"),
                Height = 32,
                MinWidth = 0,
                Padding = new Thickness(8, 0, 8, 0),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            };
            button.Click += (_, _) => open(step);
            Path.Children.Add(button);
        }
    }

    /// <summary>Creates a location bar with a fixed Up command and a scrollable path.</summary>
    public AssetLocationBar()
    {
        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(Up);
        Grid.SetColumn(_commands, 2);
        row.Children.Add(_commands);
        _note.Style = AssetResultsView.ResolveStyle("ExploreMetadataStyle");
        var scroll = new ScrollViewer
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Path, _note } },
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetColumn(scroll, 1);
        row.Children.Add(scroll);
        Content = new Border
        {
            Style = AssetResultsView.ResolveStyle("ExploreMastheadStyle"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 6, 12, 6),
            Child = row
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
    }
}
