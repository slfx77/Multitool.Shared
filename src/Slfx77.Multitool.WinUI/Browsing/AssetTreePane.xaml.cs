// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     BMT's Explore &gt; Assets tree column for every application: the source's folders and containers in their
///     original structure with a three-state check on each row, two status lines, Open archive and Up one level (Alt+Up).
///     It is the content of <see cref="Layout.AssetBrowserLayout.TreeContent" />.
/// </summary>
/// <remarks>
///     <para>
///         The application binds its tree (<see cref="Bind{TNode}" />) and answers the pane's events: a row the person
///         selects (<see cref="SelectionChanged" />), a container to open (<see cref="OpenRequested" />), a level to go up
///         to (<see cref="UpRequested" />). Selections the application makes elsewhere reach the tree silently through
///         <see cref="MirrorSelection" /> and <see cref="Reveal" />. Checks go through the source's
///         <see cref="AssetCheckSelection{TNode}" />, which propagates them; the rows show its committed states.
///     </para>
///     <para>The pane starts on the native TreeView, as BMT does. Construct, bind and change it on the UI thread.</para>
/// </remarks>
public sealed partial class AssetTreePane : UserControl
{
    private const string TreeKey = "Browser.Tree";

    private readonly AssetTreeCommands _commands;
    private readonly AssetTreeProjection _projection;
    private AssetTreeBinding? _binding;
    private readonly KeepRowInView _keep;
    private TreeViewNode? _revealed;
    private string? _containerExitName;
    private LocalizationController? _localization;

    private readonly MenuFlyoutItem _expandAll = new();
    private readonly MenuFlyoutItem _collapseAll = new();

    /// <summary>Creates the empty pane: no source, "No source opened.", Up one level hidden.</summary>
    public AssetTreePane()
    {
        InitializeComponent();
        _projection = new AssetTreeProjection(AssetTreeView);
        _keep = new KeepRowInView(AssetTreeView, ShowRevealed);
        _commands = new AssetTreeCommands(this, OpenSelectedArchiveButton, OpenSelectedArchiveLabel, UpOneLevelButton,
            UpOneLevelLabel, PaneRoot);
        AssetTreeView.SelectionChanged += AssetTreeView_SelectionChanged;
        AssetTreeView.ItemInvoked += AssetTreeView_ItemInvoked;
        AssetTreeView.Expanding += AssetTreeView_Expanding;
        _expandAll.Click += (_, _) => SetAllExpanded(true);
        _collapseAll.Click += (_, _) => SetAllExpanded(false);
        Options.Items.Add(_expandAll);
        Options.Items.Add(_collapseAll);
        BindCaptions();
        UpdateStatus();
    }

    /// <summary>
    ///     The part of the window where Alt+Up acts, such as the whole asset layout as BMT scopes it to its columns; null,
    ///     the default, is the pane itself. The accelerator is added to this element's own accelerators, so it still acts
    ///     while the tree pane is collapsed; set null again before the scope outlives the pane.
    /// </summary>
    public UIElement? AcceleratorScope
    {
        get => _commands.Scope;
        set
        {
            if (!ReferenceEquals(_commands.Scope, value))
            {
                _commands.Scope = value;
            }
        }
    }

    /// <summary>
    ///     The name of the folder Up one level leaves an opened container for (BMT's way back out of an archive it opened
    ///     from a folder's tree), or null outside one. At the tree's root Up then raises <see cref="UpRequested" /> with
    ///     no node; with no source bound Up shows only while this is set. <see cref="Unbind" /> clears it.
    /// </summary>
    public string? ContainerExitName
    {
        get => _containerExitName;
        set
        {
            if (!string.Equals(_containerExitName, value, StringComparison.Ordinal))
            {
                _containerExitName = value;
                _commands.Update();
            }
        }
    }

    /// <summary>The selected row's node, or null with no selection or no bound source.</summary>
    public object? SelectedNode => SelectedRow()?.Node;

    /// <summary>The binding the commands read, or null while no source is bound.</summary>
    internal AssetTreeBinding? CurrentBinding => _binding;

    /// <summary>Whether Open archive has an application to answer it.</summary>
    internal bool HasOpenHandler => OpenRequested is not null;

    /// <summary>Whether the application shows another level on Up one level.</summary>
    internal bool HasUpHandler => UpRequested is not null;

    /// <summary>Whether the source's name shows over the counts. Off where the page already names it.</summary>
    public bool ShowsSource
    {
        get => AssetTreeSourceText.Visibility == Visibility.Visible;
        set => AssetTreeSourceText.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Raised when the person selects a row; selections made through the pane's methods stay silent.</summary>
    public event EventHandler<AssetTreeEventArgs>? SelectionChanged;

    /// <summary>
    ///     Raised when the person invokes a row (a click, Enter or Space), including the row already selected, which
    ///     raises no <see cref="SelectionChanged" />.
    /// </summary>
    public event EventHandler<AssetTreeEventArgs>? ItemInvoked;

    /// <summary>
    ///     Raised by Open archive and by a double-click on a row the source can open. Open archive is enabled only while
    ///     this event has a handler and the selected row's node can be opened.
    /// </summary>
    public event EventHandler<AssetTreeEventArgs>? OpenRequested;

    /// <summary>
    ///     Raised by a double-click on a row the source does not open, such as BMT's playable files; set
    ///     <see cref="AssetTreeEventArgs.Handled" /> when the application acted.
    /// </summary>
    public event EventHandler<AssetTreeEventArgs>? ItemActivated;

    /// <summary>
    ///     Raised by Up one level and Alt+Up with the level to show next: the application lists it and calls
    ///     <see cref="Reveal" />, or, when the node is null, leaves the opened container for
    ///     <see cref="ContainerExitName" />. Set <see cref="AssetTreeEventArgs.Handled" /> when it acted, so Alt+Up is
    ///     consumed only then.
    /// </summary>
    public event EventHandler<AssetTreeEventArgs>? UpRequested;

    /// <summary>
    ///     Raised after a row opens and its listed children are shown. A source that gathers a node's children later
    ///     (<see cref="IBrowserTreeSource{TNode}.HasChildren" /> without children yet) starts that here, may say so with
    ///     <see cref="ShowStatus" />, and calls <see cref="Refresh" /> when they arrive.
    /// </summary>
    public event EventHandler<AssetTreeEventArgs>? NodeExpanding;

    /// <summary>
    ///     Captions the pane from the shared catalog, live with the window's language, and names its parts for UI
    ///     Automation: <c>&lt;prefix&gt;.Tree</c>, <c>.TreeSource</c>, <c>.TreeStatus</c>, <c>.OpenArchive</c> and
    ///     <c>.UpOneLevel</c>; BMT's prefix <c>Assets</c> keeps its <c>Assets.UpOneLevel</c>.
    /// </summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <param name="automationPrefix">The invariant prefix, in the form of an asset layout identifier.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The prefix is not a valid identifier.</exception>
    public void Initialize(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (!AssetPaneLayout.IsValidLayoutId(automationPrefix))
        {
            throw new ArgumentException("Invalid automation prefix.", nameof(automationPrefix));
        }

        _localization = localization;
        AutomationProperties.SetAutomationId(AssetTreeView, automationPrefix + ".Tree");
        AutomationProperties.SetAutomationId(AssetTreeSourceText, automationPrefix + ".TreeSource");
        AutomationProperties.SetAutomationId(AssetTreeStatusText, automationPrefix + ".TreeStatus");
        AutomationProperties.SetAutomationId(OpenSelectedArchiveButton, automationPrefix + ".OpenArchive");
        AutomationProperties.SetAutomationId(UpOneLevelButton, automationPrefix + ".UpOneLevel");
        _commands.Initialize(localization);
        BindCaptions();
        UpdateStatus();
    }

    /// <summary>
    ///     Shows a source's tree in place of the previous one: its root row, open when the source asks, the status lines,
    ///     and the commands. The selection is cleared first, without an event.
    /// </summary>
    /// <typeparam name="TNode">The application's own browse node.</typeparam>
    /// <param name="source">The application's tree, read on the UI thread until the next bind or unbind.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    public void Bind<TNode>(IBrowserTreeSource<TNode> source) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ClearTree();
        AssetTreeBinding binding = new AssetTreeBinding<TNode>(source, _projection.UpdateCheck);
        _binding = binding;
        _projection.Show(binding);
        UpdateStatus();
        _commands.Update();
    }

    /// <summary>
    ///     Removes the tree, as when the source closes: no rows, "No source opened.", Open archive disabled, and no way
    ///     back out of a container until the application names the next one (<see cref="ContainerExitName" />).
    /// </summary>
    public void Unbind()
    {
        ClearTree();
        _containerExitName = null;
        UpdateStatus();
        _commands.Update();
    }

    /// <summary>
    ///     Reads the source again after its filter, its listed children, its counts or its check owner changed: re-lists
    ///     the rows already listed, keeping each row's expansion, restores the selection silently while its row is still
    ///     shown, and updates the status lines and both commands.
    /// </summary>
    public void Refresh()
    {
        if (_binding is not { } binding)
        {
            return;
        }

        if (binding.SyncChecks())
        {
            _projection.RefreshChecks();
        }

        var selected = AssetTreeView.SelectedNode?.Content is AssetTreeRow row ? row.Node : null;
        _projection.Reproject();
        // Clearing a folder's children drops a selection inside it; restore it silently so nothing previews again.
        if (selected is not null && _projection.Find(selected) is { } item &&
            !ReferenceEquals(AssetTreeView.SelectedNode, item))
        {
            _projection.SelectSilently(item);
        }

        UpdateStatus();
        _commands.Update();
    }

    /// <summary>The tree's own commands, shown behind the pane title's button. An application adds its own after them.</summary>
    public MenuFlyout Options { get; } = new() { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };

    /// <summary>Opens every folder, or closes them all.</summary>
    /// <param name="expanded">Whether the folders open.</param>
    public void SetAllExpanded(bool expanded) => _projection.SetAllExpanded(expanded);

    /// <summary>Updates Open archive and Up one level, as after the level the gallery lists has changed.</summary>
    public void RefreshCommands()
    {
        _commands.Update();
    }

    /// <summary>
    ///     Selects a node's row without raising <see cref="SelectionChanged" />, as a gallery selection mirrors into the
    ///     tree: its folders are listed but not opened.
    /// </summary>
    /// <param name="node">A node of the bound source.</param>
    /// <returns>False when the node is not in the current tree or the source's filter hides it.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public bool MirrorSelection(object node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (_binding is not { } binding || !binding.Contains(node) || _projection.Find(node) is not { } item)
        {
            return false;
        }

        _projection.SelectSilently(item);
        _commands.Update();
        return true;
    }

    /// <summary>
    ///     Selects a node's row without raising <see cref="SelectionChanged" />, opens its ancestors, and brings the row
    ///     into view once the tree has laid it out: what a followed link, Up one level or a way back does to the tree.
    /// </summary>
    /// <param name="node">A node of the bound source.</param>
    /// <param name="unfold">True to show the node's own children too, as for a folder that was just opened.</param>
    /// <returns>False when the node is not in the current tree or the source's filter hides it.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    public bool Reveal(object node, bool unfold = false)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (_binding is not { } binding || !binding.Contains(node) || _projection.Find(node) is not { } item)
        {
            return false;
        }

        _projection.ExpandAncestors(node);
        if (unfold)
        {
            _projection.Expand(item, node);
        }
        _projection.SelectSilently(item);
        _commands.Update();
        // Its folders were just opened, so its row has no container yet: it is brought into view after layout.
        _revealed = item;
        _keep.Start();
        ShowRevealed();
        return true;
    }

    private void ShowRevealed()
    {
        if (_revealed is not { } item || _binding is not { } binding || !ReferenceEquals(AssetTreeView.SelectedNode, item))
        {
            return;
        }
        _ = _projection.BringIntoViewAsync(item,
            () => ReferenceEquals(_binding, binding) && ReferenceEquals(AssetTreeView.SelectedNode, item));
    }

    /// <summary>
    ///     Shows an application message on the second status line, such as BMT's "listing its actors", until the next
    ///     <see cref="Refresh" />, bind or unbind.
    /// </summary>
    /// <param name="key">The application's resource key; the shared catalog is its fallback.</param>
    /// <param name="arguments">The format arguments, copied now.</param>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    /// <exception cref="InvalidOperationException">The pane is not initialized.</exception>
    public void ShowStatus(string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        if (_localization is not { } localization)
        {
            throw new InvalidOperationException("Initialize the asset tree pane before showing a status.");
        }

        localization.Bind(AssetTreeStatusText, TextBlock.TextProperty, key, arguments);
    }

    /// <summary>Raises <see cref="OpenRequested" /> for Open archive.</summary>
    /// <param name="node">The selected row's node.</param>
    internal void RaiseOpen(object node)
    {
        OpenRequested?.Invoke(this, new AssetTreeEventArgs(node));
    }

    /// <summary>Raises <see cref="UpRequested" /> for Up one level.</summary>
    /// <param name="destination">The level to show next, or null to leave the opened container.</param>
    /// <returns>Whether the application acted.</returns>
    internal bool RaiseUp(object? destination)
    {
        var request = new AssetTreeEventArgs(destination);
        UpRequested?.Invoke(this, request);
        return request.Handled;
    }

    /// <summary>Applies the tree's accessible name.</summary>
    private void BindCaptions()
    {
        AssetTreeCommands.BindShared(_localization, _expandAll, MenuFlyoutItem.TextProperty, catalog => catalog.GetString("Table.ExpandAll"));
        AssetTreeCommands.BindShared(_localization, _collapseAll, MenuFlyoutItem.TextProperty, catalog => catalog.GetString("Table.CollapseAll"));
        AssetTreeCommands.BindShared(_localization, NoMatches, TextBlock.TextProperty, catalog => catalog.GetString("Browser.NoMatches"));
        AssetTreeCommands.BindShared(_localization, AssetTreeView, AutomationProperties.NameProperty,
            catalog => catalog.GetString(TreeKey));
    }

    /// <summary>Shows the source label and its custom count or file counts, or the no-source message.</summary>
    private void UpdateStatus()
    {
        // The source's own row stays listed without a match; the message takes the tree's place rather than cover it.
        var nothingShown = _binding is { FileCount: > 0, ShownFileCount: 0 };
        NoMatches.Visibility = nothingShown ? Visibility.Visible : Visibility.Collapsed;
        AssetTreeView.Visibility = nothingShown ? Visibility.Collapsed : Visibility.Visible;
        if (_binding is not { } binding)
        {
            AssetTreeCommands.SetDisplay(_localization, AssetTreeSourceText, TextBlock.TextProperty, string.Empty);
            AssetTreeCommands.BindShared(_localization, AssetTreeStatusText, TextBlock.TextProperty,
                BrowserTreeStatus.NoSource);
            return;
        }

        var fileCount = binding.FileCount;
        var shownFileCount = binding.ShownFileCount;
        AssetTreeCommands.SetDisplay(_localization, AssetTreeSourceText, TextBlock.TextProperty, binding.SourceLabel);
        AssetTreeCommands.BindShared(_localization, AssetTreeStatusText, TextBlock.TextProperty,
            catalog => binding.CountLine(catalog) ?? BrowserTreeStatus.Line(catalog, fileCount, shownFileCount));
    }

    /// <summary>Stops following the old source's checks, then clears the selection silently and every row.</summary>
    private void ClearTree()
    {
        var outgoing = _binding;
        _binding = null;
        outgoing?.Detach();
        _projection.Clear();
    }

    /// <summary>The selected row, when it belongs to the bound source's current opening.</summary>
    /// <returns>The row, or null.</returns>
    private AssetTreeRow? SelectedRow()
    {
        return AssetTreeView.SelectedNode?.Content is AssetTreeRow row && IsCurrent(row) ? row : null;
    }

    /// <summary>Whether a row's node belongs to the bound source's current opening.</summary>
    /// <param name="row">A row carried by a tree event.</param>
    /// <returns>False for a row of an earlier binding or a retired opening.</returns>
    private bool IsCurrent(AssetTreeRow row)
    {
        return _binding is { } binding && ReferenceEquals(row.Binding, binding) && binding.Contains(row.Node);
    }

    /// <summary>A row picked in the tree: the commands follow it; the application hears of it unless mirrored.</summary>
    /// <param name="sender">The tree.</param>
    /// <param name="args">The native change.</param>
    private void AssetTreeView_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
    {
        _commands.Update();
        if (_projection.IsMirroring || SelectedRow() is not { } row)
        {
            return;
        }

        SelectionChanged?.Invoke(this, new AssetTreeEventArgs(row.Node));
    }

    /// <summary>A click, Enter or Space on a row, the selected one included.</summary>
    /// <param name="sender">The tree.</param>
    /// <param name="args">The invocation.</param>
    private void AssetTreeView_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is TreeViewNode { Content: AssetTreeRow row } && IsCurrent(row))
        {
            ItemInvoked?.Invoke(this, new AssetTreeEventArgs(row.Node));
        }
    }

    /// <summary>Lists an opening row's children as the source answers now, then tells the application.</summary>
    /// <param name="sender">The tree.</param>
    /// <param name="args">The expansion.</param>
    private void AssetTreeView_Expanding(TreeView sender, TreeViewExpandingEventArgs args)
    {
        if (args.Node.Content is not AssetTreeRow row || !IsCurrent(row))
        {
            return;
        }

        if (_projection.ListOpening(args.Node, row.Node))
        {
            NodeExpanding?.Invoke(this, new AssetTreeEventArgs(row.Node));
        }
    }

    /// <summary>
    ///     A double-click on a row opens it as Open archive does when the source can open it; any other row goes to
    ///     <see cref="ItemActivated" />. A double-click on a row's check does nothing here.
    /// </summary>
    /// <param name="sender">The tree.</param>
    /// <param name="args">The double tap, marked handled when the application acted.</param>
    private void AssetTreeView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs args)
    {
        if (_binding is not { } binding || TappedRow(args.OriginalSource) is not { } row || !IsCurrent(row))
        {
            return;
        }

        var request = new AssetTreeEventArgs(row.Node);
        if (OpenRequested is { } open && binding.CanOpen(row.Node))
        {
            args.Handled = true;
            open(this, request);
            return;
        }

        ItemActivated?.Invoke(this, request);
        args.Handled = request.Handled;
    }

    /// <summary>Resolves a tap against a realized row; a check and the tree's empty space have no row command.</summary>
    /// <param name="originalSource">The element the tap landed on.</param>
    /// <returns>The row, or null.</returns>
    private AssetTreeRow? TappedRow(object? originalSource)
    {
        for (var element = originalSource as DependencyObject;
             element is not null && !ReferenceEquals(element, AssetTreeView);
             element = VisualTreeHelper.GetParent(element))
        {
            if (element is CheckBox)
            {
                return null;
            }

            if (element is TreeViewItem container)
            {
                return AssetTreeView.NodeFromContainer(container)?.Content as AssetTreeRow;
            }
        }

        return null;
    }

    /// <summary>Shows a realized row's committed state, a mixed one (the attached default) included.</summary>
    /// <param name="sender">The row's check box.</param>
    /// <param name="args">The load.</param>
    private void RowCheckBox_Loaded(object sender, RoutedEventArgs args)
    {
        if (sender is CheckBox { Tag: AssetTreeRow row } checkBox && IsCurrent(row))
        {
            checkBox.IsChecked = row.IsChecked;
        }
    }

    /// <summary>Commits one click through the check owner and shows its final state, even when nothing changed.</summary>
    /// <param name="sender">The row's check box.</param>
    /// <param name="args">The click.</param>
    private void RowCheckBox_Click(object sender, RoutedEventArgs args)
    {
        if (sender is not CheckBox { Tag: AssetTreeRow row } checkBox || !IsCurrent(row))
        {
            return;
        }

        row.Binding.Toggle(row.Node, checkBox.IsChecked);
        checkBox.IsChecked = row.IsChecked;
    }

    /// <summary>The Open archive button.</summary>
    /// <param name="sender">The button.</param>
    /// <param name="args">The click.</param>
    private void OpenSelectedArchive_Click(object sender, RoutedEventArgs args)
    {
        _commands.Open();
    }

    /// <summary>The Up one level button.</summary>
    /// <param name="sender">The button.</param>
    /// <param name="args">The click.</param>
    private void UpOneLevel_Click(object sender, RoutedEventArgs args)
    {
        _commands.GoUp();
    }
}
