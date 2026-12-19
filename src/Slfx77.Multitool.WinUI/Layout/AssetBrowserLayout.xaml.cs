// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     BMT's Explore &gt; Assets layout for every application: the asset tree, the gallery and the preview in three
///     columns with splitters, a 38-DIP page rail on the preview's outer edge, and a command strip below.
/// </summary>
/// <remarks>
///     <para>
///         The tree (280 DIPs, minimum 180) and the preview (420, minimum 320) are collapsible side panes; Ctrl+Shift+T
///         and Ctrl+Shift+P toggle them while focus is inside the layout. The gallery takes the rest (minimum 240), and on
///         a narrow window the side panes shrink toward their minima.
///     </para>
///     <para>
///         The rail's first page is Preview (<see cref="PreviewContent" />); <see cref="RailPages" /> adds more, such as
///         BMT's Extraction settings. One page is visible at a time, unless the application keeps Preview above the
///         open page (<see cref="ShowPreviewWithPage" />). An icon opens the preview on its page, the open page's icon
///         collapses the preview to the rail, and the rail then takes the collapsed pane's place.
///     </para>
///     <para>
///         Widths and collapsed flags persist in the application's workflow settings (<see cref="AssetPaneLayout" />):
///         flags at once, widths once a drag settles, and the preview's width only once the user has dragged it; until
///         then the preview follows the window at half of the columns. The application owns every slot's content, its
///         sources and jobs; this control owns only layout.
///     </para>
/// </remarks>
public sealed partial class AssetBrowserLayout : UserControl, IAsyncDisposable
{
    /// <summary>The tree column's content, retained while the tree pane is collapsed.</summary>
    public static readonly DependencyProperty TreeContentProperty = DependencyProperty.Register(
        nameof(TreeContent), typeof(object), typeof(AssetBrowserLayout), new PropertyMetadata(null));

    /// <summary>The gallery column's content, presented in the layout's card.</summary>
    public static readonly DependencyProperty GalleryContentProperty = DependencyProperty.Register(
        nameof(GalleryContent), typeof(object), typeof(AssetBrowserLayout), new PropertyMetadata(null,
            static (target, _) => ((AssetBrowserLayout)target).UpdateGalleryInsets()));

    /// <summary>The preview pane's optional heading, replacing the open page's caption.</summary>
    public static readonly DependencyProperty PreviewHeaderProperty = DependencyProperty.Register(
        nameof(PreviewHeader), typeof(object), typeof(AssetBrowserLayout),
        new PropertyMetadata(null, OnPreviewHeaderChanged));

    /// <summary>The Preview page's content, the first page of the rail.</summary>
    public static readonly DependencyProperty PreviewContentProperty = DependencyProperty.Register(
        nameof(PreviewContent), typeof(object), typeof(AssetBrowserLayout), new PropertyMetadata(null));

    /// <summary>The command strip under the tree, the gallery and the preview.</summary>
    public static readonly DependencyProperty BottomCommandsProperty = DependencyProperty.Register(
        nameof(BottomCommands), typeof(object), typeof(AssetBrowserLayout),
        new PropertyMetadata(null, OnBottomCommandsChanged));

    private const string TreeTitleKey = "Layout.Assets.Tree";
    private const string PreviewTitleKey = "Layout.Assets.Preview";

    private readonly RailPageCollection _railPages;
    private PanelWidthClamp? _clamp;
    private SelectorBar? _pageTabs;
    private bool _disposed;
    private LocalizationController? _localization;
    private AssetPaneLayoutStore? _paneStore;
    private bool _previewWithPage;
    private string? _titleKey;

    /// <summary>Creates the columns, the Preview page and an empty rail without binding a window or settings.</summary>
    public AssetBrowserLayout()
    {
        InitializeComponent();
        PreviewPage = new PanelRailPage { CaptionKey = PreviewTitleKey, Glyph = "\uE890" };
        _railPages = new RailPageCollection(PageHost, PreviewPageRow, OpenPageRow, PreviewPage, PreviewPagePresenter);
        _railPages.CollectionChanged += OnRailPagesChanged;
    }

    /// <summary>The tree column's content, such as the application's asset tree.</summary>
    public object? TreeContent
    {
        get => GetValue(TreeContentProperty);
        set => SetValue(TreeContentProperty, value);
    }

    /// <summary>The gallery column's content: toolbar, list or thumbnails, count line.</summary>
    public object? GalleryContent
    {
        get => GetValue(GalleryContentProperty);
        set => SetValue(GalleryContentProperty, value);
    }

    /// <summary>The preview pane's heading; null shows the open page's caption, as BMT does.</summary>
    public object? PreviewHeader
    {
        get => GetValue(PreviewHeaderProperty);
        set => SetValue(PreviewHeaderProperty, value);
    }

    /// <summary>The Preview page's content: the preview surfaces with their controls and status rows.</summary>
    public object? PreviewContent
    {
        get => GetValue(PreviewContentProperty);
        set => SetValue(PreviewContentProperty, value);
    }

    /// <summary>The command strip's content; null leaves the strip out.</summary>
    public object? BottomCommands
    {
        get => GetValue(BottomCommandsProperty);
        set => SetValue(BottomCommandsProperty, value);
    }

    /// <summary>The rail's pages after Preview, top to bottom; each has a caption key, a glyph and its content.</summary>
    /// <remarks>
    ///     Pages may be added or removed at any time; removing the open page opens Preview. A null, repeated or Preview
    ///     page is refused as it is added, and once the layout is initialized so is a page without a caption key or glyph.
    /// </remarks>
    public IList<PanelRailPage> RailPages => _railPages;

    /// <summary>Custom ItemTable cell that shares its file type glyph and check state with a thumbnail tile.</summary>
    public DataTemplate FileMarkTemplate => (DataTemplate)Resources["FileMark"];

    /// <summary>Presents a folder icon and label supplied as the content of each native tree node.</summary>
    public TreeView CreateFolderTree() => new()
    {
        ItemTemplate = (DataTemplate)Resources["FolderRow"],
        SelectionMode = TreeViewSelectionMode.Single,
        CanDragItems = false,
        CanReorderItems = false
    };

    /// <summary>Navigation shared by the tree, results and preview, typically an Up command and a breadcrumb.</summary>
    public UIElement? LocationBar
    {
        get => LocationHost.Content as UIElement;
        set => LocationHost.Content = value;
    }

    /// <summary>Before initialization, replace both in-pane tree commands with one toolbar button. Ctrl+Shift+T still works.</summary>
    public void UseTreeToolbarButton(Button toggle)
    {
        ArgumentNullException.ThrowIfNull(toggle);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_localization is not null)
        {
            throw new InvalidOperationException("Set the toolbar button before initialization.");
        }
        if (_treeButton is not null)
        {
            _treeButton.Click -= ToggleTree;
        }
        _treeButton = toggle;
        toggle.Click += ToggleTree;
    }

    private Button? _treeButton;
    private void ToggleTree(object sender, RoutedEventArgs args) => TreePane.SetCollapsed(!TreePane.IsCollapsed);

    /// <summary>Uses the Explore pane widths and inline page tabs. A custom header retains the icon rail.</summary>
    public bool UseExploreLayout
    {
        get;
        set
        {
            if (_localization is not null)
            {
                throw new InvalidOperationException("Set sizing before initialization.");
            }
            field = value;
        }
    }

    /// <summary>
    ///     The rail's first page, whose content is <see cref="PreviewContent" />. Its icon is <c>&#xE890;</c>, its
    ///     caption <c>Layout.Assets.Preview</c>; set its automation identity before <see cref="Initialize" /> to keep an
    ///     existing one, else it is <c>&lt;layout id&gt;.PreviewRail</c>.
    /// </summary>
    public PanelRailPage PreviewPage { get; }

    /// <summary>The page the preview pane shows when open, kept while it is collapsed.</summary>
    public PanelRailPage OpenRailPage => Rail.OpenPage ?? PreviewPage;

    /// <summary>Whether the preview pane is collapsed to the rail.</summary>
    public bool IsPreviewCollapsed => PreviewPane.IsCollapsed;

    /// <summary>The tree pane, for its collapsed state and its <see cref="CollapsiblePanel.CollapsedChanged" />.</summary>
    public CollapsiblePanel TreePanel => TreePane;

    /// <summary>The preview pane, for its collapsed state and its <see cref="CollapsiblePanel.CollapsedChanged" />.</summary>
    public CollapsiblePanel PreviewPanel => PreviewPane;

    /// <summary>
    ///     Stops pending layout saves after writing the last change, then retires the clamp, both panes and the rail
    ///     without disposing the application's content or localization owner.
    /// </summary>
    /// <returns>Completion after every stage has been attempted.</returns>
    /// <exception cref="AggregateException">One or more stages failed.</exception>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        List<Exception> failures = [];
        if (_treeButton is not null)
        {
            _treeButton.Click -= ToggleTree;
        }
        _railPages.CollectionChanged -= OnRailPagesChanged;
        if (_pageTabs is not null)
        {
            _pageTabs.SelectionChanged -= OnTabChanged;
        }
        Rail.Changed -= OnRailChanged;
        PreviewPane.CollapsedChanged -= OnPreviewPaneCollapsedChanged;
        if (_paneStore is not null)
        {
            try
            {
                await _paneStore.DisposeAsync();
            }
            catch (Exception failure)
            {
                failures.Add(failure);
            }
        }

        try
        {
            _clamp?.Dispose();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        try
        {
            TreePane.Dispose();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        try
        {
            PreviewPane.Dispose();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        try
        {
            Rail.Dispose();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        _clamp = null;
        _paneStore = null;
        _localization = null;
        RailPageChanged = null;
        SettingsFailed = null;
        if (failures.Count != 0)
        {
            throw new AggregateException("The asset browser layout's retirement failed.", failures);
        }
    }

    /// <summary>Raised after the open page or the preview pane's collapsed state changes, whatever asked for it.</summary>
    public event EventHandler? RailPageChanged;

    /// <summary>Reports a failed read or write of the persisted layout; the layout on screen is kept.</summary>
    public event EventHandler<Exception>? SettingsFailed;

    /// <summary>
    ///     Connects the panes, the rail, the narrow-window clamp and the persisted layout once, then restores the stored
    ///     widths and collapsed flags off the UI thread.
    /// </summary>
    /// <param name="localization">The window's live localization owner, borrowed until disposal.</param>
    /// <param name="settings">The application's workflow settings store, or null to persist nothing.</param>
    /// <param name="layoutId">
    ///     The invariant identifier naming the settings (<c>Browser.&lt;id&gt;.TreeWidth</c> and so on) and prefixing the
    ///     automation identities (<c>&lt;id&gt;.TreePanel</c>, <c>&lt;id&gt;.PreviewSplitter</c>); BMT's <c>Assets</c>
    ///     keeps both of BMT's.
    /// </param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The layout identifier is not valid, or a rail page lacks a caption key or a glyph; the layout is then left
    ///     uninitialized, so a corrected call succeeds.
    /// </exception>
    /// <exception cref="InvalidOperationException">The layout is already initialized.</exception>
    /// <exception cref="ObjectDisposedException">The layout has been disposed.</exception>
    public void Initialize(LocalizationController localization, WorkflowSettingsStore? settings, string layoutId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        if (!AssetPaneLayout.IsValidLayoutId(layoutId))
        {
            throw new ArgumentException("Invalid layout identifier.", nameof(layoutId));
        }

        if (_localization is not null)
        {
            throw new InvalidOperationException("The asset browser layout is already initialized.");
        }

        // Every page is checked before anything changes; pages added later are checked as they are added.
        PanelRail.ValidatePages(_railPages.AllPages());
        _railPages.RequireCompletePages();
        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        AutomationProperties.SetAutomationId(this, layoutId + ".Layout");
        PreviewPage.AutomationId ??= layoutId + ".PreviewRail";
        Rail.Initialize(localization);
        Rail.SetPages(_railPages.AllPages());
        RefreshPageTabs();
        AutomationProperties.SetAutomationId(TreeSplitter, layoutId + ".TreeSplitter");
        AutomationProperties.SetAutomationId(PreviewSplitter, layoutId + ".PreviewSplitter");
        BindShared(TreeSplitter, "Layout.Assets.ResizeTree", localization);
        BindShared(PreviewSplitter, "Layout.Assets.ResizePreview", localization);
        TreePane.Initialize(TreeColumn, TreeSplitter, localization, TreeTitleKey, layoutId + ".TreePanel",
            collapseToRight: false, stripWidth: AssetPaneLayout.StripWidth);
        if (_treeButton is not null)
        {
            TreePane.UseExternalCollapseButton(_treeButton);
            // Let the splitter's column disappear with the hidden tree.
            TreeGap.Width = GridLength.Auto;
        }
        PreviewPane.Initialize(PreviewColumn, PreviewSplitter, localization, PreviewTitleKey,
            layoutId + ".PreviewPanel", collapseToRight: true, stripWidth: AssetPaneLayout.StripWidth);
        if (UseExploreLayout)
        {
            UpdateGalleryInsets();
            TreePane.SetAssetInsets(true);
            if (TreeContent is AssetTreePane { Options: { } options } && _treeButton is not null)
            {
                BindShared(TreePane.SetMenu(options), "Layout.Assets.TreeOptions", localization);
            }
            PreviewPane.SetAssetInsets(false);
            _railPages.PageInset = new Thickness(12, 12, 12, 0);
            BottomCommandsPresenter.Margin = new Thickness(0);
        }
        // The preview card meets the rail at its right edge.
        if (!UseExploreLayout && PreviewPane.FindName("ExpandedCard") is Border card)
        {
            card.CornerRadius = new CornerRadius(8, 0, 0, 8);
            card.BorderThickness = new Thickness(1, 1, 0, 1);
        }

        Rail.Changed += OnRailChanged;
        PreviewPane.CollapsedChanged += OnPreviewPaneCollapsedChanged;
        _clamp = new PanelWidthClamp(Columns, TreeColumn, GalleryColumn, PreviewColumn)
        {
            IsLeftPaneExpanded = UseExploreLayout ? () => !TreePane.IsCollapsed : null,
            // Two tiles side by side with their insets.
            PreferredMiddleWidth = UseExploreLayout ? 326 : 0
        };
        _paneStore = new AssetPaneLayoutStore(Columns, _clamp.AvailableColumnWidth, TreeColumn, GalleryColumn, PreviewColumn, TreePane,
            PreviewPane, settings, layoutId, OnSettingsFailed, UseExploreLayout);
        ShowOpenPage();
        _paneStore.Restore();
    }

    /// <summary>
    ///     Opens the preview pane on <paramref name="page" />, as BMT's Extract selected opens its extraction page and a
    ///     newly previewed asset returns to Preview. Does nothing when the pane already shows it.
    /// </summary>
    /// <param name="page"><see cref="PreviewPage" /> or one of <see cref="RailPages" />.</param>
    /// <exception cref="ArgumentNullException">The page is null.</exception>
    /// <exception cref="ArgumentException">The page is not on the rail.</exception>
    /// <exception cref="InvalidOperationException">The layout is not initialized yet.</exception>
    /// <exception cref="ObjectDisposedException">The layout has been disposed.</exception>
    public void ShowRailPage(PanelRailPage page)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(page);
        if (_localization is null)
        {
            throw new InvalidOperationException("Initialize the asset browser layout before showing a page.");
        }

        Rail.Show(page);
    }

    /// <summary>
    ///     Keeps the Preview page on screen above the open page, or stops doing so, as BMT shows the previewed movie
    ///     above Extraction settings so the clip range sits under the playing movie. Preview then takes the pane's upper
    ///     row (1*) and the open page the lower (1.15*); otherwise, and while Preview itself is open, one page fills the
    ///     pane. The application decides from its selection, as BMT's extraction pane did.
    /// </summary>
    /// <param name="show">True to keep Preview above a page other than Preview.</param>
    /// <exception cref="ObjectDisposedException">The layout has been disposed.</exception>
    public void ShowPreviewWithPage(bool show)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_previewWithPage == show)
        {
            return;
        }

        _previewWithPage = show;
        ShowOpenPage();
    }

    /// <summary>Groups the layout for assistive technology while keeping its panes' own peers.</summary>
    /// <returns>A group peer named by the layout's automation identity.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new AssetBrowserLayoutAutomationPeer(this);
    }

    /// <summary>Puts the application's heading in the preview pane, or the open page's caption without one.</summary>
    /// <param name="target">The layout.</param>
    /// <param name="args">The old and new heading; neither is disposed.</param>
    private static void OnPreviewHeaderChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        var layout = (AssetBrowserLayout)target;
        layout.PreviewPane.HeaderContent = args.NewValue ?? layout.PageTitle;
        layout.RefreshPageTabs();
    }

    private void UpdateGalleryInsets()
    {
        // The results control owns its insets so the command bar can reach both pane edges.
        if (UseExploreLayout && GalleryCard is not null)
        {
            GalleryCard.Padding = GalleryContent is AssetResultsView ? new Thickness(0) : new Thickness(12, 7, 12, 0);
        }
    }

    /// <summary>Shows the command strip only while it has content.</summary>
    /// <param name="target">The layout.</param>
    /// <param name="args">The old and new strip content.</param>
    private static void OnBottomCommandsChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        ((AssetBrowserLayout)target).BottomCommandsPresenter.Visibility =
            args.NewValue is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Binds a layout caption from the Shared catalog, live with the window's language.</summary>
    /// <param name="target">The element.</param>
    /// <param name="key">The Shared resource key.</param>
    /// <param name="localization">The window's localization owner.</param>
    private static void BindShared(DependencyObject target, string key, LocalizationController localization)
    {
        localization.Bind(target, AutomationProperties.NameProperty,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }

    /// <summary>Gives each added page a presenter, retires removed pages' presenters, and updates the rail.</summary>
    /// <param name="sender">The page collection.</param>
    /// <param name="args">The change.</param>
    private void OnRailPagesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _railPages.SyncPresenters();
        if (_localization is not null)
        {
            Rail.SetPages(_railPages.AllPages());
            RefreshPageTabs();
            ShowOpenPage();
        }
    }

    /// <summary>Applies the rail's state: the pane collapses or expands with it and shows the open page.</summary>
    /// <param name="sender">The rail.</param>
    /// <param name="args">The change notification.</param>
    private void OnRailChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        PreviewPane.SetCollapsed(Rail.IsCollapsed);
        ShowOpenPage();
        RailPageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     The rail takes over the collapsed preview pane's column, focus included, and gives it back on expand; the rail
    ///     then learns the new state, whatever collapsed the pane (its arrow, Ctrl+Shift+P, a restored layout).
    /// </summary>
    /// <param name="sender">The preview pane.</param>
    /// <param name="args">The completed transition.</param>
    private void OnPreviewPaneCollapsedChanged(object? sender, EventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        var collapsed = PreviewPane.IsCollapsed;
        var moveFocus = collapsed && XamlRoot is { } root &&
            ReferenceEquals(FocusManager.GetFocusedElement(root), PreviewPane.FindName("ExpandButton"));
        Grid.SetColumn(Rail, collapsed ? 4 : 5);
        Rail.Width = collapsed ? AssetPaneLayout.StripWidth : PanelRail.DefaultWidth;
        Rail.CornerRadius = collapsed ? new CornerRadius(8) : new CornerRadius(0, 8, 8, 0);
        PreviewPane.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        Rail.Visibility = collapsed || RailShownWhileOpen ? Visibility.Visible : Visibility.Collapsed;
        if (moveFocus)
        {
            Rail.FocusOpenPageToggle();
        }

        Rail.SetCollapsed(collapsed);
    }

    /// <summary>
    /// Whether the rail stays beside the open preview pane: always outside the Explore layout, and there only while it
    /// holds pages that are not offered as tabs. A pane with no pages of its own folds with its header button.
    /// </summary>
    private bool RailShownWhileOpen => !UseExploreLayout || (_pageTabs is null && _railPages.Count > 0);

    private void RefreshPageTabs()
    {
        if (!UseExploreLayout || _localization is null || _disposed)
        {
            return;
        }
        if (_pageTabs is not null)
        {
            _pageTabs.SelectionChanged -= OnTabChanged;
        }
        _pageTabs = null;
        Rail.Visibility = Visibility.Visible;
        if (PreviewHeader is not null || _railPages.Count == 0)
        {
            PreviewPane.HeaderContent = PreviewHeader ?? PageTitle;
            Rail.Visibility = PreviewPane.IsCollapsed || RailShownWhileOpen ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        var tabs = new SelectorBar { Style = (Style)Application.Current.Resources["WorkspacePanelTabsStyle"] };
        foreach (var page in _railPages.AllPages())
        {
            var tab = new SelectorBarItem { Tag = page, Style = (Style)Application.Current.Resources["WorkspacePanelTabStyle"] };
            _localization.Bind(tab, SelectorBarItem.TextProperty, page.CaptionKey);
            if (page.AutomationId is { } id)
            {
                AutomationProperties.SetAutomationId(tab, id + ".Tab");
            }
            tabs.Items.Add(tab);
            if (ReferenceEquals(page, OpenRailPage))
            {
                tabs.SelectedItem = tab;
            }
        }
        _pageTabs = tabs;
        tabs.SelectionChanged += OnTabChanged;
        PreviewPane.HeaderContent = tabs;
        if (!PreviewPane.IsCollapsed)
        {
            Rail.Visibility = Visibility.Collapsed;
        }
    }

    private void OnTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem?.Tag is PanelRailPage page && !ReferenceEquals(page, OpenRailPage))
        {
            ShowRailPage(page);
        }
    }

    /// <summary>Shows the open page's presenter (with Preview's above it when asked) and names the page in the heading.</summary>
    private void ShowOpenPage()
    {
        var open = OpenRailPage;
        _railPages.Present(open, _previewWithPage);
        if (_pageTabs is not null)
        {
            _pageTabs.SelectedItem = _pageTabs.Items.FirstOrDefault(item => ReferenceEquals(item.Tag, open));
        }
        if (_localization is { } localization && !string.Equals(_titleKey, open.CaptionKey, StringComparison.Ordinal))
        {
            _titleKey = open.CaptionKey;
            localization.Bind(PageTitle, TextBlock.TextProperty, open.CaptionKey);
        }
    }

    /// <summary>Forwards a persistence failure to the application.</summary>
    /// <param name="failure">The read or write failure.</param>
    private void OnSettingsFailed(Exception failure)
    {
        SettingsFailed?.Invoke(this, failure);
    }

    /// <summary>Ctrl+Shift+T while focus is inside the layout: shows or hides the tree pane.</summary>
    /// <param name="sender">The accelerator.</param>
    /// <param name="args">The invocation, marked handled.</param>
    private void ToggleTreePane_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_disposed || _localization is null)
        {
            return;
        }

        TreePane.SetCollapsed(!TreePane.IsCollapsed);
        args.Handled = true;
    }

    /// <summary>Ctrl+Shift+P while focus is inside the layout: shows or hides the preview pane.</summary>
    /// <param name="sender">The accelerator.</param>
    /// <param name="args">The invocation, marked handled.</param>
    private void TogglePreviewPane_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_disposed || _localization is null)
        {
            return;
        }

        PreviewPane.SetCollapsed(!PreviewPane.IsCollapsed);
        args.Handled = true;
    }
}
