using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using DisplayLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Combines retained native search, view selection, filters and actions in a responsive browser toolbar.</summary>
/// <remarks>
///     The caller owns filtering, actions and their content localization. All access occurs on the owning UI thread.
///     Source replacement and navigation never reset the query or recreate the gallery.
/// </remarks>
public sealed partial class BrowserFilterToolbar : UserControl, IGalleryFilterHeader
{
    private readonly PresentationActivity _activity;
    private readonly List<CommandPlacement> _placements = [];
    private Task? _disposeTask;
    private bool _disposed;
    private HorizontalAlignment _filtersAlignment = HorizontalAlignment.Right;
    private LocalizationController? _localization;

    /// <summary>Creates retained native controls without reading settings or acquiring a browser source.</summary>
    public BrowserFilterToolbar()
    {
        InitializeComponent();
        _activity = new PresentationActivity(this, HideFlyouts);
        ViewSelector.SettingsFailed += OnSettingsFailed;
        foreach (var command in Commands.Children)
        {
            ((FrameworkElement)command).SizeChanged += OnCommandSizeChanged;
        }

        Unloaded += OnUnloaded;
    }

    /// <summary>The exact user-entered query; display-language changes do not rewrite it.</summary>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed and a new value is assigned.</exception>
    /// <exception cref="ArgumentNullException">A null query is assigned.</exception>
    public string Query
    {
        get => SearchBox.Text;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(value);
            SearchBox.Text = value;
        }
    }

    /// <summary>Optional caller-owned command before the existing browser commands, included in the same responsive rows.</summary>
    public UIElement? LeadingCommand
    {
        get => LeadingCommandHost.Content as UIElement;
        set => SetCommandContent(LeadingCommandHost, value);
    }

    /// <summary>Optional caller-owned command after the existing browser commands, included in the same responsive rows.</summary>
    public UIElement? TrailingCommand
    {
        get => TrailingCommandHost.Content as UIElement;
        set => SetCommandContent(TrailingCommandHost, value);
    }

    private void SetCommandContent(ContentControl host, UIElement? command)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(host.Content, command)) return;

        host.Content = command;
        host.Visibility = command is null ? Visibility.Collapsed : Visibility.Visible;
        InvalidateMeasure();
    }

    /// <summary>Optional application-owned filter controls; null removes the dropdown without changing the query.</summary>
    /// <remarks>
    ///     Bind each filter's display text through the supplied window localization controller, including
    ///     before its first opening. The toolbar never owns or disposes domain filter controls.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed and new content is assigned.</exception>
    public UIElement? Filters
    {
        get => FiltersHost.Content as UIElement;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(FiltersHost.Content, value))
            {
                return;
            }

            HideFilters();
            FiltersHost.Content = value;
            FiltersButton.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            if (value is not null && _localization is not null)
            {
                DisplayLocalization.SetContext(value, _localization);
            }
        }
    }

    /// <summary>Optional application-owned workflow actions; null removes the action dropdown without changing browser state.</summary>
    /// <remarks>
    ///     Bind each action's display text through the supplied window localization controller, including
    ///     before its first opening. Content is borrowed; replacing it or disposing the toolbar never disposes actions.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed and new content is assigned.</exception>
    public UIElement? Actions
    {
        get => ActionsHost.Content as UIElement;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (ReferenceEquals(ActionsHost.Content, value))
            {
                return;
            }

            HideActions();
            ActionsHost.Content = value;
            ActionsButton.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            if (value is not null && _localization is not null)
            {
                DisplayLocalization.SetContext(value, _localization);
            }
        }
    }

    /// <summary>Whether Select all and Clear selection are shown beside the view buttons; hidden by default.</summary>
    /// <remarks>
    ///     The application decides what each command covers, such as the rows left by the current search, and
    ///     answers <see cref="SelectAllRequested" /> and <see cref="SelectNoneRequested" />.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed and a new value is assigned.</exception>
    public bool SelectionCommandsVisible
    {
        get => SelectionCommands.Visibility == Visibility.Visible;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            SelectionCommands.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Whether the sort menu button is shown after the other commands; hidden by default.</summary>
    /// <remarks>
    ///     BMT's Assets gallery shows it in both views, so Thumbnail mode, which has no column header, can sort. The
    ///     application, or the shared table the toolbar belongs to, fills the menu from <see cref="SortMenuOpening" />.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed and a new value is assigned.</exception>
    public bool SortCommandVisible
    {
        get => SortButton.Visibility == Visibility.Visible;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            SortButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Disables input immediately and drains all accepted view-setting writes once.</summary>
    /// <returns>The retained shutdown task, including any prior preference-write failure.</returns>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(_disposeTask ??= DisposeCoreAsync());
    }

    /// <summary>Reports a changed query after native text input or a programmatic assignment.</summary>
    public event EventHandler? SearchChanged;

    /// <summary>Forwards recoverable workflow-setting failures from the existing shared view selector.</summary>
    public event EventHandler<Exception>? SettingsFailed;

    /// <summary>Forwards the Select all command; the application checks the items it considers current.</summary>
    public event RoutedEventHandler? SelectAllRequested;

    /// <summary>Forwards the Clear selection command; the application clears its own checks.</summary>
    public event RoutedEventHandler? SelectNoneRequested;

    /// <summary>Raised as the sort menu opens, with the menu to fill; its previous entries are still in it.</summary>
    public event EventHandler<MenuFlyout>? SortMenuOpening;

    internal void UseLabeledViews() => ViewSelector.UseLabels();

    /// <summary>Leaves the thumbnail size control out, for a bar in a narrow panel.</summary>
    internal void HideThumbnailSize() => ViewSelector.HideSize();

    /// <summary>Draws Filters as a funnel with a menu arrow, so it fits beside labeled view buttons; its name becomes the tooltip.</summary>
    internal void UseFilterIcon()
    {
        FiltersButton.Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                new FontIcon { Glyph = "\uE71C", FontSize = 14 },
                new FontIcon { Glyph = "\uE70D", FontSize = 10 },
            },
        };
        FiltersButton.Padding = new Thickness(8, 0, 8, 0);
        _filtersAlignment = HorizontalAlignment.Left;
        FiltersButton.HorizontalAlignment = _filtersAlignment;
        ToolTipService.SetToolTip(FiltersButton, FiltersLabel);
        InvalidateMeasure();
    }

    /// <summary>Names what the search field searches, such as Search NPCs, in place of the common caption.</summary>
    /// <param name="caption">The caption in the application's catalog.</param>
    /// <exception cref="InvalidOperationException">The toolbar is not configured yet.</exception>
    public void SetSearchCaption(Func<IStringCatalog, string> caption)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(caption);
        if (_localization is not { } localization)
        {
            throw new InvalidOperationException("The browser filter toolbar is not configured.");
        }
        localization.Bind(SearchBox, TextBox.PlaceholderTextProperty, caption);
        localization.Bind(SearchBox, AutomationProperties.NameProperty, caption);
    }

    /// <summary>Connects live search, filter and action captions once for a native list without thumbnail view controls.</summary>
    /// <param name="localization">The window-owned localization controller, including for detached flyout controls.</param>
    /// <exception cref="ArgumentNullException">The localization controller is null.</exception>
    /// <exception cref="InvalidOperationException">The toolbar was already configured in either mode.</exception>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed.</exception>
    /// <remarks>
    ///     No gallery or view settings are acquired. The current query and application-owned controls
    ///     remain intact, and display-language changes update captions even before either flyout first opens.
    /// </remarks>
    public void InitializeSearch(LocalizationController localization)
    {
        InitializeCaptions(localization);
        ViewSelector.Visibility = Visibility.Collapsed;
    }

    /// <summary>Connects the retained gallery and live shared captions once, optionally restoring its view preference.</summary>
    /// <param name="gallery">The existing browser presentation controlled by the view buttons.</param>
    /// <param name="localization">The window-owned localization controller, including for detached flyout controls.</param>
    /// <param name="settings">Optional workflow persistence; omitting it leaves the gallery's current view mode intact.</param>
    /// <returns>Completion of the selector's initial settings read; the search control is enabled without a source.</returns>
    /// <exception cref="ArgumentNullException">The gallery or localization controller is null.</exception>
    /// <exception cref="InvalidOperationException">The toolbar was already configured.</exception>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed.</exception>
    public async Task InitializeAsync(ThumbnailGallery gallery, LocalizationController localization,
        BrowserViewSettings? settings = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(gallery);
        InitializeCaptions(localization);
        await ViewSelector.InitializeAsync(gallery, localization, settings);
    }

    /// <summary>Keeps search usable by moving complete native commands below it when the pane is narrow.</summary>
    /// <param name="availableSize">The parent allocation, including any toolbar padding and border.</param>
    /// <returns>The native grid's desired size after optional command wrapping.</returns>
    /// <remarks>
    ///     Measures the retained command groups at their current natural widths, including live
    ///     translations and text scaling. Search keeps at least 160 effective pixels on a shared row;
    ///     narrower panes give it the full row. Native grid rows retain commands that no longer fit.
    ///     No controls, queries, selection, focus, or event subscriptions are replaced during reflow.
    /// </remarks>
    protected override Size MeasureOverride(Size availableSize)
    {
        var commandWidth = 0.0;
        var commandCount = 0;
        foreach (var command in Commands.Children)
        {
            if (command.Visibility != Visibility.Visible)
            {
                continue;
            }

            command.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (commandCount++ > 0)
            {
                commandWidth += 8;
            }

            var commandMargin = ((FrameworkElement)command).Margin;
            commandWidth += command.DesiredSize.Width - commandMargin.Left - commandMargin.Right;
        }

        var width = availableSize.Width - Padding.Left - Padding.Right - BorderThickness.Left - BorderThickness.Right;
        var stacked = commandCount > 0 && double.IsFinite(width) && width < 160 + 8 + commandWidth;
        Grid.SetRow(Commands, stacked ? 1 : 0);
        Grid.SetColumn(Commands, stacked ? 0 : 1);
        Grid.SetColumnSpan(Commands, stacked ? 2 : 1);
        Grid.SetColumnSpan(SearchBox, stacked ? 2 : 1);
        var margin = stacked ? new Thickness(0, WorkspaceMetrics.Inset, 0, 0) : new Thickness(8, 0, 0, 0);
        Commands.Margin = commandCount == 0 ? new Thickness(0) : margin;
        ArrangeCommandRows(stacked ? Math.Max(0, width) : double.PositiveInfinity);
        return base.MeasureOverride(availableSize);
    }

    /// <summary>Assigns whole command groups to native rows without reparenting focused or open controls.</summary>
    /// <param name="availableWidth">The available command-row width; infinity keeps a single compact row.</param>
    /// <remarks>
    ///     Leading margins position the groups independently, so a long caption on a later row
    ///     cannot widen an earlier row's columns. Existing desired widths include their prior margins;
    ///     removing those margins before calculating prevents feedback across measure passes. The grid
    ///     determines each row's natural height and inherits flow direction, themes and native focus.
    /// </remarks>
    private void ArrangeCommandRows(double availableWidth)
    {
        _placements.Clear();
        var row = 0;
        var rowWidth = 0.0;
        foreach (var child in Commands.Children)
        {
            var command = (FrameworkElement)child;
            if (command.Visibility != Visibility.Visible)
            {
                continue;
            }

            var desiredWidth = Math.Max(0, command.DesiredSize.Width - command.Margin.Left - command.Margin.Right);
            var left = rowWidth > 0 ? rowWidth + 8 : 0;
            if (left > 0 && left + desiredWidth > availableWidth)
            {
                row++;
                left = 0;
            }

            _placements.Add(new CommandPlacement(command, row, left, desiredWidth));
            rowWidth = left + desiredWidth;
        }

        PlaceCommands();

        while (Commands.RowDefinitions.Count <= row)
        {
            Commands.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        while (Commands.RowDefinitions.Count > row + 1)
        {
            Commands.RowDefinitions.RemoveAt(Commands.RowDefinitions.Count - 1);
        }
    }

    /// <summary>Positions the planned groups, packing Filters and any later group on its row against the row's end.</summary>
    /// <remarks>
    ///     A captioned Filters ends its row. An application command that follows it on the same row, such as BMT's sort
    ///     menu, is packed beside it at the end, so the right-aligned Filters is never drawn over that command. Every
    ///     group keeps its leading offset too, so the compact single-row toolbar column still reserves the whole row.
    /// </remarks>
    private void PlaceCommands()
    {
        var anchor = -1;
        if (_filtersAlignment == HorizontalAlignment.Right)
        {
            for (var index = 0; index < _placements.Count; index++)
            {
                if (ReferenceEquals(_placements[index].Command, FiltersButton))
                {
                    anchor = index;
                    break;
                }
            }
        }

        for (var index = 0; index < _placements.Count; index++)
        {
            var placement = _placements[index];
            Grid.SetRow(placement.Command, placement.Row);
            if (anchor < 0 || index < anchor || placement.Row != _placements[anchor].Row)
            {
                placement.Command.HorizontalAlignment = ReferenceEquals(placement.Command, FiltersButton)
                    ? _filtersAlignment
                    : HorizontalAlignment.Left;
                placement.Command.Margin = new Thickness(placement.Left, 0, 0, 0);
                continue;
            }

            var trailing = 0.0;
            for (var next = index + 1; next < _placements.Count && _placements[next].Row == placement.Row; next++)
            {
                trailing += 8 + _placements[next].Width;
            }

            placement.Command.HorizontalAlignment = HorizontalAlignment.Right;
            placement.Command.Margin = new Thickness(placement.Left, 0, trailing, 0);
        }
    }

    /// <summary>Remeasures command offsets after a retained native template adopts new text or font metrics.</summary>
    /// <param name="sender">The command group whose native arranged size changed.</param>
    /// <param name="args">Its new measured and arranged dimensions.</param>
    /// <remarks>Template remeasurement can occur after the toolbar's measure pass during live localization.</remarks>
    private void OnCommandSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (!_disposed)
        {
            InvalidateMeasure();
        }
    }

    /// <summary>Configures both toolbar modes through the same live bindings without rewriting search, filter or action state.</summary>
    /// <param name="localization">The window-owned caption and detached-content localization controller.</param>
    /// <exception cref="ArgumentNullException">The localization controller is null.</exception>
    /// <exception cref="InvalidOperationException">Either toolbar mode was already initialized.</exception>
    /// <exception cref="ObjectDisposedException">The toolbar has been disposed.</exception>
    private void InitializeCaptions(LocalizationController localization)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        if (_localization is not null)
        {
            throw new InvalidOperationException("The browser filter toolbar is already configured.");
        }

        _localization = localization;
        Bind(SearchBox, TextBox.PlaceholderTextProperty, "Browser.Search", localization);
        Bind(SearchBox, AutomationProperties.NameProperty, "Browser.Search", localization);
        Bind(FiltersButton, AutomationProperties.NameProperty, "Browser.Filters", localization);
        Bind(FiltersLabel, TextBlock.TextProperty, "Browser.Filters", localization);
        Bind(FiltersHeading, TextBlock.TextProperty, "Browser.Filters", localization);
        Bind(ActionsButton, AutomationProperties.NameProperty, "Browser.Actions", localization);
        Bind(ActionsButton, ToolTipService.ToolTipProperty, "Browser.Actions", localization);
        Bind(ActionsHeading, TextBlock.TextProperty, "Browser.Actions", localization);
        Bind(SelectAllButton, AutomationProperties.NameProperty, "Selection.All", localization);
        Bind(SelectAllButton, ToolTipService.ToolTipProperty, "Selection.All", localization);
        Bind(SelectNoneButton, AutomationProperties.NameProperty, "Selection.None", localization);
        Bind(SelectNoneButton, ToolTipService.ToolTipProperty, "Selection.None", localization);
        Bind(SortButton, AutomationProperties.NameProperty, "Browser.Sort", localization);
        Bind(SortButton, ToolTipService.ToolTipProperty, "Browser.Sort", localization);
        DisplayLocalization.SetContext(FiltersHost, localization);
        DisplayLocalization.SetContext(ActionsHost, localization);
        if (Filters is { } filters)
        {
            DisplayLocalization.SetContext(filters, localization);
        }

        if (Actions is { } actions)
        {
            DisplayLocalization.SetContext(actions, localization);
        }
    }

    /// <summary>Binds a shared caption directly to a retained target, including unopened flyout content.</summary>
    /// <param name="target">The native display property owner.</param>
    /// <param name="property">The display-only dependency property; never the search text.</param>
    /// <param name="key">The invariant shared resource key.</param>
    /// <param name="localization">The window's existing language selection and binding owner.</param>
    private static void Bind(DependencyObject target, DependencyProperty property, string key,
        LocalizationController localization)
    {
        localization.Bind(target, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }

    /// <summary>Publishes query input without enumerating sources or running decoder work.</summary>
    /// <param name="sender">The native search field.</param>
    /// <param name="args">The native text-change notification.</param>
    private void OnSearchTextChanged(object sender, TextChangedEventArgs args)
    {
        if (!_disposed)
        {
            SearchChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Forwards one Select all click with the toolbar as sender.</summary>
    private void OnSelectAllClick(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            SelectAllRequested?.Invoke(this, args);
        }
    }

    /// <summary>Forwards one Clear selection click with the toolbar as sender.</summary>
    private void OnSelectNoneClick(object sender, RoutedEventArgs args)
    {
        if (!_disposed)
        {
            SelectNoneRequested?.Invoke(this, args);
        }
    }

    /// <summary>Lets the application or the shared table fill the sort menu just before it shows.</summary>
    /// <param name="sender">The sort menu.</param>
    /// <param name="args">Unused.</param>
    private void OnSortMenuOpening(object sender, object args)
    {
        if (!_disposed)
        {
            SortMenuOpening?.Invoke(this, SortMenu);
        }
    }

    /// <summary>Preserves the selector's failure object while exposing the composed toolbar as sender.</summary>
    /// <param name="sender">The existing view selector.</param>
    /// <param name="error">The recoverable read or write failure.</param>
    private void OnSettingsFailed(object? sender, Exception error)
    {
        if (!_disposed)
        {
            SettingsFailed?.Invoke(this, error);
        }
    }

    /// <summary>Dismisses the detached filter flyout without resetting retained search or view state.</summary>
    private void HideFilters()
    {
        FiltersFlyout.Hide();
    }

    /// <summary>Dismisses the detached actions flyout without changing application-owned workflow options.</summary>
    private void HideActions()
    {
        ActionsFlyout.Hide();
    }

    /// <summary>Dismisses both detached flyouts when the presentation is deactivated, retaining browser and action state.</summary>
    private void HideFlyouts()
    {
        HideFilters();
        HideActions();
        SortMenu.Hide();
    }

    /// <summary>Closes detached filter and action content even when an already hidden toolbar is unloaded.</summary>
    /// <param name="sender">The retained toolbar.</param>
    /// <param name="args">The native unload notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        HideFlyouts();
    }

    /// <summary>Detaches observers and closes both flyouts before awaiting the existing selector's disposal.</summary>
    /// <returns>Completion of the underlying selector's queued preference writes.</returns>
    private async Task DisposeCoreAsync()
    {
        _disposed = true;
        IsEnabled = false;
        HideFlyouts();
        _activity.Dispose();
        Unloaded -= OnUnloaded;
        SearchBox.TextChanged -= OnSearchTextChanged;
        ViewSelector.SettingsFailed -= OnSettingsFailed;
        foreach (var command in Commands.Children)
        {
            ((FrameworkElement)command).SizeChanged -= OnCommandSizeChanged;
        }

        SearchChanged = null;
        SettingsFailed = null;
        SelectAllRequested = null;
        SelectNoneRequested = null;
        SortMenuOpening = null;
        _localization = null;
        await ViewSelector.DisposeAsync();
    }

    /// <summary>One visible command group's planned native row, leading offset and natural width.</summary>
    /// <param name="Command">The retained command group.</param>
    /// <param name="Row">Its command-grid row.</param>
    /// <param name="Left">Its leading offset on that row.</param>
    /// <param name="Width">Its desired width without the toolbar's margins.</param>
    private readonly record struct CommandPlacement(FrameworkElement Command, int Row, double Left, double Width);
}
