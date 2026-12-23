using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Navigation;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>Provides the common AWT-derived window layout around capability-registered application content.</summary>
/// <remarks>
///     The host window owns its sources, localization controller, destination registration and native title-bar
///     integration.
/// </remarks>
public sealed partial class ApplicationShell : UserControl
{
    /// <summary>The application-specific title; branding is separate from translated navigation.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(ApplicationShell), new PropertyMetadata("Multitool", OnTitleChanged));

    /// <summary>The application's full-color or symbolic icon displayed by the native title bar before its title.</summary>
    public static readonly DependencyProperty IconSourceProperty = DependencyProperty.Register(
        nameof(IconSource), typeof(IconSource), typeof(ApplicationShell), new PropertyMetadata(null));

    /// <summary>The persistent application workspace; normal navigation changes its retained presenters.</summary>
    public static readonly DependencyProperty WorkspaceProperty = DependencyProperty.Register(
        nameof(Workspace), typeof(object), typeof(ApplicationShell), new PropertyMetadata(null));

    /// <summary>Optional domain navigation controls aligned with the current sidebar boundary.</summary>
    public static readonly DependencyProperty TitleActionsProperty = DependencyProperty.Register(
        nameof(TitleActions), typeof(object), typeof(ApplicationShell),
        new PropertyMetadata(null, OnTitleActionsChanged));

    /// <summary>
    ///     Optional trailing actions hosted in the native right header before its reserved drag region and caption
    ///     controls.
    /// </summary>
    public static readonly DependencyProperty TrailingTitleActionsProperty = DependencyProperty.Register(
        nameof(TrailingTitleActions), typeof(object), typeof(ApplicationShell),
        new PropertyMetadata(null, OnTitleActionsChanged));

    private StackPanel? _leadingTitleRow;
    private LocalizationController? _localization;
    private TextBlock? _nativeTitleText;
    private RecordHistoryButtons? _recordHistory;
    private ContentPresenter? _titleActionsPresenter;
    private bool _titleLayoutSubscribed;
    private bool _titleWidthConstrained;
    private ContentPresenter? _trailingTitleActionsPresenter;
    private double _unconstrainedTitleMaxWidth;
    private (double Compact, double Expanded)? _previousAssetsThresholds;

    /// <summary>Creates the shared native navigation, title bar, workspace presenter and collapsed empty status row.</summary>
    public ApplicationShell()
    {
        InitializeComponent();
        MainNavigation.SelectionChanged += OnNavigationSelectionChanged;
        Loaded += OnShellLoaded;
        Unloaded += OnShellUnloaded;
        ApplyTitleActions();
        var strings = SharedStrings.Create();
        ExploreGroup.Content = strings.GetString("Explore.Title");
        PreferencesItem.Content = strings.GetString("Settings.Title");
        StatusMessage.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnStatusChanged);
        ProgressPanel.RegisterPropertyChangedCallback(VisibilityProperty, OnStatusChanged);
    }

    /// <summary>The branding displayed in the shared title-bar region.</summary>
    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The game or source above the workspace. An empty label removes the entire row.</summary>
    public string SourceLabel
    {
        get => SourceHeader.SourceLabel;
        set
        {
            SourceHeader.SourceLabel = value;
            SourceHeader.Visibility = string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>The native icon source; ownership and resource URI resolution remain with the consuming application.</summary>
    public IconSource? IconSource
    {
        get => (IconSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }

    /// <summary>The retained root containing the application's registered views and settings destination.</summary>
    public object? Workspace
    {
        get => GetValue(WorkspaceProperty);
        set => SetValue(WorkspaceProperty, value);
    }

    /// <summary>The application's optional leading navigation actions, retained across destination changes.</summary>
    public object? TitleActions
    {
        get => GetValue(TitleActionsProperty);
        set => SetValue(TitleActionsProperty, value);
    }

    /// <summary>The application's optional help or other trailing actions, retained in the native right header.</summary>
    public object? TrailingTitleActions
    {
        get => GetValue(TrailingTitleActionsProperty);
        set => SetValue(TrailingTitleActionsProperty, value);
    }

    /// <summary>The implemented application tools appended after the shared Explore group.</summary>
    public IList<object> ToolItems => MainNavigation.MenuItems;

    /// <summary>The implemented application footer destinations appended beside global settings.</summary>
    public IList<object> FooterItems => MainNavigation.FooterMenuItems;

    /// <summary>The common navigation control; the host registers implemented destination items and selection handling.</summary>
    public NavigationView Navigation => MainNavigation;

    /// <summary>Mounts the workspace's destinations at rail depth zero and keeps the existing group for local tools.</summary>
    public void MountExploreNavigation(Controls.ExploreShell workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var items = workspace.NavigationItems;
        if (items.Any(item => MainNavigation.MenuItems.Contains(item) || ExploreGroup.MenuItems.Contains(item)))
        {
            throw new InvalidOperationException("The Explore destinations are already mounted.");
        }

        MainNavigation.PaneTitle = ExploreGroup.Content?.ToString() ?? string.Empty;
        _localization?.Bind(MainNavigation, NavigationView.PaneTitleProperty, catalog =>
            SharedStrings.Create(catalog.Culture, _localization.Language.IsPseudoLocalized).GetString("Explore.Title"));
        MainNavigation.ExpandedModeThresholdWidth = 1101;
        MainNavigation.CompactModeThresholdWidth = 751;
        MainNavigation.CompactPaneLength = 54;
        var index = 0;
        foreach (var item in items.OrderBy(item => item.Tag is "assets" ? 0 : item.Tag is "data" ? 1 : 2))
        {
            MainNavigation.MenuItems.Insert(index++, item);
        }
        ExploreGroup.IsExpanded = false;
        // The pane's title already says Explore; the group stays only for an application that mounts items in it.
        if (ExploreGroup.MenuItems.Count == 0)
        {
            ExploreGroup.Visibility = Visibility.Collapsed;
        }
        MainNavigation.OpenPaneLength = 216;
    }

    /// <summary>Keeps the rail compact on Assets at snapped widths. Other destinations keep their original thresholds.</summary>
    public bool UseAssetsNavigationThresholds { get; set; } = true;

    /// <summary>The shared Explore group accepting persistent Data, Maps and Assets items.</summary>
    public NavigationViewItem ExploreNavigationItem => ExploreGroup;

    /// <summary>The common global preferences destination.</summary>
    public NavigationViewItem SettingsNavigationItem => PreferencesItem;

    /// <summary>The native TitleBar control passed to SetTitleBar; it owns caption insets and interactive drag regions.</summary>
    public FrameworkElement TitleBar => WindowTitleBar;

    /// <summary>The existing status target for raw diagnostics or keyed localization bindings.</summary>
    public TextBlock StatusElement => StatusMessage;

    /// <summary>The common operation progress group, visible while a host publishes progress.</summary>
    public StackPanel ProgressElement => ProgressPanel;

    /// <summary>The current operation's translated description.</summary>
    public TextBlock ProgressLabelElement => ProgressLabel;

    /// <summary>The shared determinate or indeterminate progress display.</summary>
    public ProgressBar ProgressBarElement => OperationProgress;

    /// <summary>Requests that retained controls dismiss transient UI before a host switches navigation destinations.</summary>
    /// <remarks>
    ///     Raised synchronously on the UI thread before consuming windows' navigation handlers.
    ///     Subscribers dismiss only their own popups and detach when their control's lifetime ends;
    ///     the notification does not stop playback, release sources or replace workspace controls.
    /// </remarks>
    public event EventHandler? DismissTransientUiRequested;

    /// <summary>Associates the window's display controller without replacing any navigation or workspace objects.</summary>
    /// <param name="localization">The window-owned controller, disposed by the host after draining its work.</param>
    public void BindLocalization(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        localization.Bind(ExploreGroup, ContentControl.ContentProperty, catalog =>
            SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString("Explore.Title"));
        localization.Bind(PreferencesItem, ContentControl.ContentProperty, catalog =>
            SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString("Settings.Title"));
        _recordHistory?.BindLocalization(localization);
    }

    /// <summary>
    ///     Puts BMT's Back and Forward buttons in the title bar, before the application's title actions, over a record
    ///     document's history. They stay collapsed until the owner holds record navigation, follow its history, and
    ///     answer Alt+Left and Alt+Right.
    /// </summary>
    /// <param name="owner">
    ///     The record document; it raises <see cref="IRecordHistoryOwner.HistoryChanged" /> when its history or its
    ///     ownership of record navigation changes, as BMT's Data pane holds it only while presented.
    /// </param>
    /// <param name="acceleratorScope">
    ///     The element focus must be inside for Alt+Left and Alt+Right, such as the record document: BMT answers the
    ///     keys only inside its record tab. Null answers them anywhere in the window.
    /// </param>
    /// <exception cref="ArgumentNullException">The owner is null.</exception>
    /// <exception cref="InvalidOperationException">A record history is already attached.</exception>
    public void AttachRecordHistory(IRecordHistoryOwner owner, UIElement? acceleratorScope = null)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (_recordHistory is not null)
        {
            throw new InvalidOperationException("The shell already shows a record history.");
        }

        _titleActionsPresenter ??= new ContentPresenter { VerticalAlignment = VerticalAlignment.Center };
        if (ReferenceEquals(WindowTitleBar.Content, _titleActionsPresenter))
        {
            // The presenter moves into the leading row, before which the title bar releases it.
            WindowTitleBar.Content = null;
        }

        _titleActionsPresenter.Margin = default;
        _recordHistory = new RecordHistoryButtons(owner, acceleratorScope, UpdateTitleAlignment);
        if (_localization is not null)
        {
            _recordHistory.BindLocalization(_localization);
        }

        _leadingTitleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        _leadingTitleRow.Children.Add(_recordHistory.Panel);
        _leadingTitleRow.Children.Add(_titleActionsPresenter);
        ApplyTitleActions();
    }

    /// <summary>
    ///     The Records pages on screen in this window, once <see cref="ShowRecordHistory" /> gave their Back and
    ///     Forward to the title bar; null while pages keep the buttons in their own toolbar.
    /// </summary>
    internal RecordPageHistory? RecordPages { get; private set; }

    /// <summary>
    ///     Puts the Records page's Back and Forward in the title bar, where BMT has them, instead of in the page's
    ///     toolbar (owner, December 21: "Title bar like BMT"). Call once while building the window; every Records
    ///     page shown in this window afterwards uses the title bar by itself.
    /// </summary>
    /// <exception cref="InvalidOperationException">The application attached a record history of its own.</exception>
    public void ShowRecordHistory()
    {
        if (RecordPages is not null)
        {
            return;
        }

        var pages = new RecordPageHistory();
        AttachRecordHistory(pages);
        RecordPages = pages;
    }

    /// <summary>
    ///     Appends a tool section to the navigation, as BMT's Assets and Recovery sections: a separator, a header and
    ///     the section's items, flat, after the Explore group and earlier sections.
    /// </summary>
    /// <param name="headerKey">The header's caption key in the window's catalog, which falls back to the Shared catalog.</param>
    /// <param name="items">The section's tool items, in order; the application routes their selection.</param>
    /// <exception cref="InvalidOperationException">The window's localization has not been bound.</exception>
    /// <exception cref="ArgumentException">
    ///     The key is blank, or the section is empty, holds a null or repeated item, or holds an item already in the
    ///     navigation.
    /// </exception>
    /// <exception cref="ArgumentNullException">The item list is null.</exception>
    public void AddToolSection(string headerKey, IEnumerable<NavigationViewItem> items)
    {
        var localization = _localization ??
                           throw new InvalidOperationException("Bind the shell's localization before adding tools.");
        ArgumentException.ThrowIfNullOrWhiteSpace(headerKey);
        ArgumentNullException.ThrowIfNull(items);
        var section = items.ToArray();
        if (section.Length == 0 || section.Any(item => item is null) ||
            section.Distinct().Count() != section.Length ||
            section.Any(item =>
                MainNavigation.MenuItems.Contains(item) || MainNavigation.FooterMenuItems.Contains(item)))
        {
            throw new ArgumentException("A tool section needs new, distinct items.", nameof(items));
        }

        var header = new NavigationViewItemHeader();
        localization.Bind(header, ContentControl.ContentProperty, headerKey);
        MainNavigation.MenuItems.Add(new NavigationViewItemSeparator());
        MainNavigation.MenuItems.Add(header);
        foreach (var item in section)
        {
            MainNavigation.MenuItems.Add(item);
        }
    }

    /// <summary>Notifies retained controls before application handlers switch the visible destination.</summary>
    /// <param name="sender">This shell's native navigation control.</param>
    /// <param name="args">The native selection change; applications continue to own its destination routing.</param>
    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        DismissTransientUiRequested?.Invoke(this, EventArgs.Empty);
        if (!UseAssetsNavigationThresholds)
        {
            return;
        }

        var id = args.SelectedItem is NavigationViewItem item ? AutomationProperties.GetAutomationId(item) : null;
        if (id == "Explore.assets" || id?.StartsWith("Explore.assets.", StringComparison.Ordinal) == true)
        {
            _previousAssetsThresholds ??= (sender.CompactModeThresholdWidth, sender.ExpandedModeThresholdWidth);
            sender.CompactModeThresholdWidth = 761;
            sender.ExpandedModeThresholdWidth = 1440;
        }
        else if (_previousAssetsThresholds is { } previous)
        {
            _previousAssetsThresholds = null;
            sender.CompactModeThresholdWidth = previous.Compact;
            sender.ExpandedModeThresholdWidth = previous.Expanded;
        }
    }

    /// <summary>Adapts the existing object-valued title actions without creating a second window or remounting the workspace.</summary>
    /// <param name="sender">The shell whose application-supplied title actions changed.</param>
    /// <param name="args">The former and current content values owned by the host.</param>
    private static void OnTitleActionsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((ApplicationShell)sender).ApplyTitleActions();
    }

    /// <summary>Refreshes the native displayed title while retaining the complete public branding value.</summary>
    /// <param name="sender">The shell whose application title changed.</param>
    /// <param name="args">The previous and current title dependency-property values.</param>
    private static void OnTitleChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((ApplicationShell)sender).UpdateTitleAlignment();
    }

    /// <summary>Retains one presenter for arbitrary host content and leaves an empty native title bar compact.</summary>
    private void ApplyTitleActions()
    {
        if (WindowTitleBar is null)
        {
            return;
        }

        // Without a record history the leading row does not exist and the title bar holds the presenter alone.
        if (TitleActions is null)
        {
            WindowTitleBar.Content = _leadingTitleRow;
            if (_titleActionsPresenter is not null)
            {
                _titleActionsPresenter.Content = null;
            }
        }
        else
        {
            _titleActionsPresenter ??= new ContentPresenter { VerticalAlignment = VerticalAlignment.Center };
            _titleActionsPresenter.Content = TitleActions;
            WindowTitleBar.Content = _leadingTitleRow ?? (UIElement)_titleActionsPresenter;
        }

        if (TrailingTitleActions is null)
        {
            WindowTitleBar.RightHeader = null;
            if (_trailingTitleActionsPresenter is not null)
            {
                _trailingTitleActionsPresenter.Content = null;
            }
        }
        else
        {
            _trailingTitleActionsPresenter ??= new ContentPresenter { VerticalAlignment = VerticalAlignment.Center };
            _trailingTitleActionsPresenter.Content = TrailingTitleActions;
            WindowTitleBar.RightHeader = _trailingTitleActionsPresenter;
        }

        UpdateTitleAlignment();
    }

    /// <summary>Adjusts only leading content spacing after native title or sidebar layout changes.</summary>
    /// <param name="sender">The shell receiving the completed layout notification.</param>
    /// <param name="args">The framework layout notification.</param>
    private void OnTitleLayoutUpdated(object? sender, object args)
    {
        UpdateTitleAlignment();
    }

    /// <summary>Observes title geometry only while this shell is mounted.</summary>
    /// <param name="sender">The mounted shell.</param>
    /// <param name="args">The framework loaded notification.</param>
    private void OnShellLoaded(object sender, RoutedEventArgs args)
    {
        if (_titleLayoutSubscribed)
        {
            return;
        }

        // NavigationView's template binds its own SplitView to the platform overlay radius.
        // Square just that rail, leaving flyouts and other controls on their normal theme.
        MainNavigation.ApplyTemplate();
        if (VisualTreeHelper.GetChildrenCount(MainNavigation) > 0 &&
            VisualTreeHelper.GetChild(MainNavigation, 0) is FrameworkElement root &&
            root.FindName("RootSplitView") is SplitView rail)
        {
            rail.CornerRadius = new CornerRadius(0);
        }

        _titleLayoutSubscribed = true;
        LayoutUpdated += OnTitleLayoutUpdated;
        UpdateTitleAlignment();
    }

    /// <summary>Detaches layout observation when the shell leaves its visual tree.</summary>
    /// <param name="sender">The unmounted shell.</param>
    /// <param name="args">The framework unloaded notification.</param>
    private void OnShellUnloaded(object sender, RoutedEventArgs args)
    {
        if (!_titleLayoutSubscribed)
        {
            return;
        }

        LayoutUpdated -= OnTitleLayoutUpdated;
        _titleLayoutSubscribed = false;
        RestoreTitleWidth();
        _nativeTitleText = null;
    }

    /// <summary>Aligns navigation with the sidebar while the stock title bar retains caption insets and drag-region ownership.</summary>
    /// <remarks>
    ///     A compact sidebar hides only the native displayed title when leading navigation is present, preserving the icon and
    ///     public title.
    ///     In minimal mode the icon may occupy more width than a closed zero-width pane; leading actions follow that branding
    ///     without overlap.
    ///     Measurements use the arranged presenter rather than fixed icon, title or caption pixel widths. A half-DIP tolerance
    ///     prevents layout churn.
    /// </remarks>
    private void UpdateTitleAlignment()
    {
        if (WindowTitleBar is null || MainNavigation is null)
        {
            return;
        }

        var hasNavigation = (TitleActions is not null &&
                             TitleActions is not FrameworkElement { Visibility: Visibility.Collapsed }) ||
                            _recordHistory is { IsShown: true };
        var leading = _leadingTitleRow ?? (FrameworkElement?)_titleActionsPresenter;
        var sidebarWidth = 0d;
        if (MainNavigation.IsPaneOpen)
        {
            sidebarWidth = MainNavigation.OpenPaneLength;
        }
        else if (MainNavigation.DisplayMode != NavigationViewDisplayMode.Minimal)
        {
            sidebarWidth = MainNavigation.CompactPaneLength;
        }

        var displayedTitle = !hasNavigation || sidebarWidth >= MainNavigation.OpenPaneLength ? Title : string.Empty;
        if (WindowTitleBar.Title != displayedTitle)
        {
            WindowTitleBar.Title = displayedTitle;
        }

        if (!hasNavigation)
        {
            RestoreTitleWidth();
            if (leading is { } inactivePresenter && inactivePresenter.Margin != default)
            {
                inactivePresenter.Margin = default;
            }

            return;
        }

        if (leading is not { IsLoaded: true } presenter)
        {
            return;
        }

        var currentLeft = presenter.TransformToVisual(this).TransformPoint(new Point()).X;
        var unpaddedLeft = currentLeft - presenter.Margin.Left;
        if (string.IsNullOrEmpty(displayedTitle))
        {
            RestoreTitleWidth();
        }
        else if (GetNativeTitleText() is { IsLoaded: true } nativeTitle)
        {
            // The arranged content starts after the native icon, title and margins.
            // Removing just the actual title width measures all non-title spacing.
            var maximumTitleWidth = Math.Max(0, sidebarWidth - (unpaddedLeft - nativeTitle.ActualWidth));
            if (Math.Abs(nativeTitle.MaxWidth - maximumTitleWidth) >= 0.5)
            {
                if (!_titleWidthConstrained)
                {
                    _unconstrainedTitleMaxWidth = nativeTitle.MaxWidth;
                    _titleWidthConstrained = true;
                }

                nativeTitle.MaxWidth = maximumTitleWidth;
            }
        }

        var desiredMargin = Math.Max(0, sidebarWidth - unpaddedLeft);
        if (Math.Abs(presenter.Margin.Left - desiredMargin) >= 0.5)
        {
            presenter.Margin = new Thickness(desiredMargin, 0, 0, 0);
        }
    }

    /// <summary>Finds the pinned native title text without traversing application action content or copying its template.</summary>
    /// <returns>The existing native text block, or null while its deferred template part is not instantiated.</returns>
    /// <remarks>WinUI 2.3.6 places PART_TitleText directly inside the template's root Grid and already uses CharacterEllipsis.</remarks>
    private TextBlock? GetNativeTitleText()
    {
        if (_nativeTitleText is { IsLoaded: true })
        {
            return _nativeTitleText;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(WindowTitleBar); index++)
        {
            if (VisualTreeHelper.GetChild(WindowTitleBar, index) is not Panel root)
            {
                continue;
            }

            foreach (var child in root.Children)
            {
                if (child is TextBlock { Name: "PART_TitleText" } text)
                {
                    _nativeTitleText = text;
                    return text;
                }
            }
        }

        return null;
    }

    /// <summary>Restores the native title's previous width constraint when leading navigation no longer needs space.</summary>
    private void RestoreTitleWidth()
    {
        if (!_titleWidthConstrained || _nativeTitleText is null)
        {
            return;
        }

        _nativeTitleText.MaxWidth = _unconstrainedTitleMaxWidth;
        _titleWidthConstrained = false;
    }

    /// <summary>Only allocates the status row's height when it contains a visible message.</summary>
    /// <param name="sender">The existing shared status text control.</param>
    /// <param name="property">The changed text dependency property.</param>
    private void OnStatusChanged(DependencyObject sender, DependencyProperty property)
    {
        StatusMessage.Visibility = string.IsNullOrEmpty(StatusMessage.Text) ? Visibility.Collapsed : Visibility.Visible;
        StatusRow.Visibility = StatusMessage.Visibility == Visibility.Visible ||
                               ProgressPanel.Visibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;
    }
}
