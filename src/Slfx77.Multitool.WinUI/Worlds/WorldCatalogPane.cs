// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Workspaces;
using WinRT;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>The catalog pane of a world viewer: a searchable tree of groups, entries and child entries.</summary>
/// <remarks>
///     Nodes are created lazily as groups expand, so a catalog of a quarter of a million entries costs only its root
///     groups until the user opens one. Searching (debounced by 200 milliseconds, as the World tab's browsers are) keeps
///     each match with its group path and parent entries through <see cref="WorldCatalogFilter" />, and expands the
///     result when it has at most 500 matches. Activating an entry (click or Enter) asks the host to open it; arrow keys
///     only move the focus, so browsing never loads a world. Labels show the name and count; entries that offer no view
///     are marked as having no map. A label is one line, trimmed with an ellipsis at the pane's edge, with the whole
///     label as its tooltip (<see cref="WorldCatalogRowMarkup" />). The pane is the body of the Maps page's list: the
///     page's list bar carries its <see cref="Title" /> and the list's footer its <see cref="Count" />. Use on the UI thread.
/// </remarks>
[GeneratedWinRTExposedType]
internal sealed partial class WorldCatalogPane : UserControl, IDisposable
{
    private const int AutoExpandLimit = 500;
    private readonly WorldCatalogThumbnails _thumbnails;
    private readonly DispatcherQueueTimer _debounce;
    private readonly TextBlock _empty = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 6, 12, 0) };
    private readonly Dictionary<string, TreeViewNode> _entryNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<TreeViewNode, object> _items = new(ReferenceEqualityComparer.Instance);
    private readonly Action<WorldEntry> _requestEntry;
    private WorldCatalog? _catalog;
    private bool _disposed;
    private IStringCatalog? _groupStrings;
    private string? _selectedEntryId;
    private IStringCatalog _strings = SharedStrings.Create();
    private string? _captionsKey;

    /// <summary>Creates an empty pane.</summary>
    /// <param name="requestEntry">Called when the user activates an entry.</param>
    internal WorldCatalogPane(Action<WorldEntry> requestEntry)
    {
        _requestEntry = requestEntry;
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        // The search stands at the top of the list as on every workspace list; the thumbnail choice joins it below.
        var top = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(WorkspaceMetrics.Inset), Children = { SearchBox } };
        layout.Children.Add(top);
        Grid.SetRow(Tree, 1);
        Grid.SetRow(_empty, 1);
        layout.Children.Add(Tree);
        layout.Children.Add(_empty);
        Count.VerticalAlignment = VerticalAlignment.Center;
        Content = layout;
        _thumbnails = new WorldCatalogThumbnails(this, layout, top, _empty);
        _debounce = DispatcherQueue.CreateTimer();
        _debounce.Interval = TimeSpan.FromMilliseconds(200);
        _debounce.IsRepeating = false;
        _debounce.Tick += OnDebounceTick;
        SearchBox.TextChanged += OnSearchChanged;
        Tree.Expanding += OnExpanding;
        Tree.ItemInvoked += OnItemInvoked;
        AutomationProperties.SetAutomationId(this, "World.Catalog");
        AutomationProperties.SetAutomationId(SearchBox, "World.Catalog.Search");
        AutomationProperties.SetAutomationId(Count, "World.Catalog.Count");
        AutomationProperties.SetLiveSetting(Count, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(Tree, "World.Catalog.Tree");
        AutomationProperties.SetAutomationId(_empty, "World.Catalog.Empty");
        RefreshText();
        UpdateSummary();
    }

    /// <summary>Gets the search box, for hosts and probes that drive it through its automation peer.</summary>
    internal TextBox SearchBox { get; } = new();

    /// <summary>The entry or match count, which the host shows as the list's footer.</summary>
    internal TextBlock Count { get; } = new()
    {
        Style = (Style)Application.Current.Resources["ExploreMetadataStyle"],
        TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap
    };

    /// <summary>The list's title in the current words, as its accessible name reads it.</summary>
    internal string Title { get; private set; } = string.Empty;

    /// <summary>Reads the list's title from a window catalog, before or after this pane has adopted it.</summary>
    /// <param name="own">The window's catalog, which holds an application's list words under its captions key; null without a window.</param>
    /// <param name="shared">Shared's catalog in the same language.</param>
    internal string TitleIn(IStringCatalog? own, IStringCatalog shared) =>
        _captionsKey is { } key && own is not null ? own.GetString(key + ".Title") : shared.GetString("World.Catalog");

    /// <summary>Gets the tree, whose root nodes are the shown root groups; each row is one trimmed line.</summary>
    internal TreeView Tree { get; } = new()
    {
        SelectionMode = TreeViewSelectionMode.Single,
        ItemTemplate = (DataTemplate)XamlReader.Load(WorldCatalogRowMarkup.Text)
    };

    /// <summary>Gets the current filter, or null without a catalog.</summary>
    internal WorldCatalogFilter? Filter { get; private set; }

    /// <summary>Shares the current catalog state with the owned thumbnail presentation.</summary>
    internal WorldCatalog? Catalog => _catalog;
    internal IStringCatalog Strings => _strings;
    internal bool IsDisposed => _disposed;
    internal string? SelectedEntryId { get => _selectedEntryId; set => _selectedEntryId = value; }
    internal WorldEntry? SelectedTreeEntry => Tree.SelectedNode is { } node &&
        _items.TryGetValue(node, out var value) ? value as WorldEntry : null;

    /// <summary>The optional retained gallery, for the existing native world probe.</summary>
    internal ThumbnailGallery? ThumbnailGallery => _thumbnails.Gallery;

    /// <summary>Stops publication while retaining source owners until asynchronous retirement succeeds.</summary>
    internal void CancelThumbnails() => _thumbnails.Cancel();

    /// <summary>Drains borrowers before releasing their provider; failed owners remain available for retry.</summary>
    internal Task RetireThumbnailsAsync() => _thumbnails.RetireAsync();

    /// <summary>Drains source and selector ownership before final synchronous UI cleanup.</summary>
    internal Task RetireForDisposalAsync() => _thumbnails.RetireForDisposalAsync();

    /// <summary>Adopts the provider after its predecessor retired.</summary>
    internal void SetThumbnailProvider(IWorldCatalogThumbnailProvider provider, WorldCatalog catalog,
        CancellationToken token) => _thumbnails.SetProvider(provider, catalog, token);

    /// <summary>Activates the exact current entry after the thumbnail presenter validates its occurrence.</summary>
    internal void RequestEntry(WorldEntry entry) => _requestEntry(entry);

    /// <summary>Stops the search timer and detaches every handler; the tree is emptied.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debounce.Stop();
        _debounce.Tick -= OnDebounceTick;
        SearchBox.TextChanged -= OnSearchChanged;
        Tree.Expanding -= OnExpanding;
        Tree.ItemInvoked -= OnItemInvoked;
        _thumbnails.Dispose();
        ClearNodes();
        _catalog = null;
        Filter = null;
    }

    /// <summary>Shows a catalog, or nothing, keeping the search text.</summary>
    /// <param name="catalog">The catalog, or null.</param>
    internal void SetCatalog(WorldCatalog? catalog)
    {
        if (_disposed)
        {
            return;
        }

        _catalog = catalog;
        _selectedEntryId = null;
        Rebuild();
    }

    /// <summary>Applies a display catalog to every label and accessible name.</summary>
    /// <param name="key">The window catalog key of the list's words, or null for Shared's.</param>
    internal void SetCaptions(string? key)
    {
        _captionsKey = key;
        RefreshText();
        UpdateSummary();
    }

    /// <summary>The list's own words: the application's, under its key, once its catalog is mounted.</summary>
    /// <remarks>
    ///     The application's five strings all sit under its key (<c>.Title</c> for the heading), so a resource file
    ///     compiled by makepri holds the key only as a scope: a key that is both a resource and a scope is refused
    ///     (PRI175). The shared words keep their own title key.
    /// </remarks>
    private (IStringCatalog Strings, string Title, string Key) Captions =>
        _captionsKey is { } key && _groupStrings is { } own ? (own, key + ".Title", key) : (_strings, "World.Catalog", "World.Catalog");

    internal void SetStrings(IStringCatalog strings, IStringCatalog? groupStrings)
    {
        _strings = strings;
        _groupStrings = groupStrings;
        RefreshText();
        foreach (var (node, item) in _items)
        {
            node.Content = Label(item);
        }

        _thumbnails.RefreshStrings();
        UpdateSummary();
    }

    /// <summary>Reveals and selects an entry's node without asking the host to open it.</summary>
    /// <param name="entryId">The entry identity, or null to clear the selection.</param>
    /// <returns>False when the entry is not in the catalog or is hidden by the search.</returns>
    internal bool SelectEntry(string? entryId)
    {
        if (_disposed)
        {
            return false;
        }

        _selectedEntryId = entryId;
        _thumbnails.Select(entryId);
        if (entryId is null || _catalog is null || Filter is null ||
            !_catalog.TryGetEntry(entryId, out var entry) || !Filter.IsVisible(entry))
        {
            Tree.SelectedNode = null;
            return false;
        }

        IList<TreeViewNode> level = Tree.RootNodes;
        foreach (var group in _catalog.GetGroupPath(entryId))
        {
            if (Find(level, group) is not { } groupNode)
            {
                return false;
            }

            Expand(groupNode);
            level = groupNode.Children;
        }

        var chain = new Stack<WorldEntry>();
        for (var current = entry; current is not null;)
        {
            chain.Push(current);
            current = current.ParentId is { } parentId && _catalog.TryGetEntry(parentId, out var parent)
                ? parent
                : null;
        }

        while (chain.TryPop(out var current))
        {
            if (Find(level, current) is not { } node)
            {
                return false;
            }

            if (chain.Count == 0)
            {
                Tree.SelectedNode = node;
                return true;
            }

            Expand(node);
            level = node.Children;
        }

        return false;
    }

    /// <summary>Rebuilds the root nodes for the current catalog and search text.</summary>
    private void Rebuild()
    {
        _debounce.Stop();
        ClearNodes();
        Filter = _catalog is null ? null : new WorldCatalogFilter(_catalog, SearchBox.Text);
        if (Filter is not null)
        {
            foreach (var group in Filter.GetVisibleSubgroups(null))
            {
                Tree.RootNodes.Add(GroupNode(group));
            }

            if (Filter.IsActive && Filter.MatchCount <= AutoExpandLimit)
            {
                foreach (var node in Tree.RootNodes)
                {
                    ExpandAll(node);
                }
            }

            if (_selectedEntryId is { } selected && _entryNodes.TryGetValue(selected, out var selectedNode))
            {
                Tree.SelectedNode = selectedNode;
            }
        }

        _thumbnails.RefreshItems();
        UpdateSummary();
    }

    /// <summary>Removes every node and forgets their items.</summary>
    private void ClearNodes()
    {
        Tree.RootNodes.Clear();
        _items.Clear();
        _entryNodes.Clear();
    }

    /// <summary>Creates a group node whose children are created when it first expands.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The node.</returns>
    private TreeViewNode GroupNode(WorldCatalogGroup group)
    {
        var node = new TreeViewNode
        {
            Content = Label(group),
            HasUnrealizedChildren = Filter!.GetVisibleSubgroups(group.Id).Count > 0 ||
                                    Filter.GetVisibleEntries(group.Id).Count > 0
        };
        _items[node] = group;
        return node;
    }

    /// <summary>Creates an entry node whose child entries are created when it first expands.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The node.</returns>
    private TreeViewNode EntryNode(WorldEntry entry)
    {
        var node = new TreeViewNode
        {
            Content = Label(entry),
            HasUnrealizedChildren = Filter!.GetVisibleChildren(entry.Id).Count > 0
        };
        _items[node] = entry;
        _entryNodes[entry.Id] = node;
        return node;
    }

    /// <summary>Creates a node's children once.</summary>
    /// <param name="node">A group or entry node.</param>
    private void Populate(TreeViewNode node)
    {
        if (!node.HasUnrealizedChildren || Filter is not { } filter)
        {
            return;
        }

        node.HasUnrealizedChildren = false;
        switch (_items.GetValueOrDefault(node))
        {
            case WorldCatalogGroup group:
                foreach (var subgroup in filter.GetVisibleSubgroups(group.Id))
                {
                    node.Children.Add(GroupNode(subgroup));
                }

                foreach (var entry in filter.GetVisibleEntries(group.Id))
                {
                    node.Children.Add(EntryNode(entry));
                }

                break;
            case WorldEntry parent:
                foreach (var child in filter.GetVisibleChildren(parent.Id))
                {
                    node.Children.Add(EntryNode(child));
                }

                break;
        }
    }

    /// <summary>Creates a node's children if needed and expands it.</summary>
    /// <param name="node">The node.</param>
    private void Expand(TreeViewNode node)
    {
        Populate(node);
        node.IsExpanded = true;
    }

    /// <summary>Expands a node and every node below it.</summary>
    /// <param name="node">The node.</param>
    private void ExpandAll(TreeViewNode node)
    {
        Expand(node);
        foreach (var child in node.Children)
        {
            ExpandAll(child);
        }
    }

    /// <summary>Finds the node of a group or entry among siblings.</summary>
    /// <param name="level">The sibling nodes.</param>
    /// <param name="item">The group or entry.</param>
    /// <returns>The node, or null.</returns>
    private TreeViewNode? Find(IList<TreeViewNode> level, object item)
    {
        return level.FirstOrDefault(node => _items.TryGetValue(node, out var value) && ReferenceEquals(value, item));
    }

    /// <summary>Formats a group or entry label.</summary>
    /// <param name="item">The group or entry.</param>
    /// <returns>The label.</returns>
    private string Label(object item)
    {
        return item is WorldCatalogGroup group
            ? WorldCatalogFilter.FormatGroupLabel(group, _groupStrings ?? _strings)
            : WorldCatalogFilter.FormatEntryCaption((WorldEntry)item, _strings);
    }

    /// <summary>Creates a group's or entry's children as the user expands it.</summary>
    /// <param name="sender">The tree.</param>
    /// <param name="args">The expanding node.</param>
    private void OnExpanding(TreeView sender, TreeViewExpandingEventArgs args)
    {
        if (!_disposed && args.Node is { } node)
        {
            Populate(node);
        }
    }

    /// <summary>Asks the host to open an activated entry.</summary>
    /// <param name="sender">The tree.</param>
    /// <param name="args">The activated node.</param>
    private void OnItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (_disposed || args.InvokedItem is not TreeViewNode node ||
            !_items.TryGetValue(node, out var item) || item is not WorldEntry entry)
        {
            return;
        }

        _selectedEntryId = entry.Id;
        _requestEntry(entry);
    }

    /// <summary>Restarts the search delay after each keystroke.</summary>
    /// <param name="sender">The search box.</param>
    /// <param name="args">The change.</param>
    private void OnSearchChanged(object sender, TextChangedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }

        _debounce.Stop();
        _debounce.Start();
    }

    /// <summary>Applies the search text after the delay.</summary>
    /// <param name="sender">The timer.</param>
    /// <param name="args">Unused.</param>
    private void OnDebounceTick(DispatcherQueueTimer sender, object args)
    {
        if (!_disposed)
        {
            Rebuild();
        }
    }

    /// <summary>Refreshes the title, search captions and accessible names.</summary>
    private void RefreshText()
    {
        var (strings, title, key) = Captions;
        Title = strings.GetString(title);
        AutomationProperties.SetName(this, Title);
        AutomationProperties.SetName(Tree, Title);
        AutomationProperties.SetName(SearchBox, strings.GetString(key + ".Search"));
        SearchBox.PlaceholderText = strings.GetString(key + ".SearchPlaceholder");
    }

    /// <summary>Shows the entry or match count and the empty-state text.</summary>
    private void UpdateSummary()
    {
        if (_catalog is null || Filter is null)
        {
            Count.Text = "";
            _empty.Text = "";
            _empty.Visibility = Visibility.Collapsed;
            return;
        }

        var total = _catalog.Entries.Count;
        var (strings, _, key) = Captions;
        Count.Text = Filter.IsActive
            ? strings.Format(key + ".Matches", Filter.MatchCount, total)
            : strings.Format(key + ".Count", total);
        string? emptyKey = null;
        if (total == 0)
        {
            emptyKey = "World.Catalog.Empty";
        }
        else if (Filter.MatchCount == 0)
        {
            emptyKey = "World.Catalog.NoMatches";
        }

        _empty.Text = emptyKey is null ? "" : _strings.GetString(emptyKey);
        _empty.Visibility = emptyKey is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
