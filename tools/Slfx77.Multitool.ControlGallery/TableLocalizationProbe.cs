using System.Collections;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;
using Windows.Foundation;
using DisplayLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises live header localization through mounted native table behavior and real sort commands.</summary>
internal sealed class TableLocalizationProbe : IDisposable
{
    private readonly string _name;
    private readonly LocalizationController _localization;
    private readonly Grid _host = new() { Height = 120 };
    private readonly Grid _header = new();
    private readonly ListView _items = new() { SelectionMode = ListViewSelectionMode.Single };
    private readonly Button _key = new();
    private readonly Button _value = new();
    private readonly DependencyProperty _contentProperty = ContentControl.ContentProperty;
    private readonly object[] _rows =
    [
        new GalleryContextProbeTile { DisplayName = "B", Kind = "2" },
        new GalleryContextProbeTile { DisplayName = "A", Kind = "1" }
    ];
    private bool _disposed;

    /// <summary>Builds a table whose two captions have direct bindings, optionally also owning its host context.</summary>
    /// <param name="localization">The existing probe window's display controller.</param>
    /// <param name="hostContext">Whether the table host explicitly carries that same controller.</param>
    private TableLocalizationProbe(LocalizationController localization, bool hostContext)
    {
        _localization = localization;
        _name = hostContext ? "host-context" : "header-context-only";
        _items.ItemTemplate = (DataTemplate)new GalleryContextProbeResources()["GalleryContextProbeRowTemplate"];
        _host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_value, 1);
        Grid.SetRow(_items, 1);
        _header.Children.Add(_key);
        _header.Children.Add(_value);
        _host.Children.Add(_header);
        _host.Children.Add(_items);
        if (hostContext) DisplayLocalization.SetContext(_host, localization);
        localization.Bind(_key, _contentProperty, "First");
        localization.Bind(_value, _contentProperty, "Second");
        AutomationProperties.SetAutomationId(_key, "TableLocalization." + _name + ".Key");
        AutomationProperties.SetAutomationId(_value, "TableLocalization." + _name + ".Value");
        AutomationProperties.SetAutomationId(_items, "TableLocalization." + _name + ".Rows");
        FileTableBehavior.SetSortProperty(_key, "DisplayName");
        FileTableBehavior.SetSortProperty(_value, "Kind");
        FileTableBehavior.SetHeader(_host, _header);
        FileTableBehavior.SetItemsView(_host, _items);
        FileTableBehavior.SetIsEnabled(_host, true);
        FileTableBehavior.SetSource(_host, _rows);
    }

    /// <summary>Compares explicit host ownership with directly bound header ownership without recreating either table.</summary>
    /// <param name="mount">The live window panel; it must not supply a localization context to these sibling fixtures.</param>
    /// <param name="localization">The existing controller with First/Second English and French fixture resources.</param>
    /// <param name="observations">Retains diagnostic values even if a later assertion fails.</param>
    /// <param name="require">The window's counted assertion callback.</param>
    /// <returns>Completion after both mounted tables are checked and their native behavior is detached.</returns>
    internal static async Task RunAsync(Panel mount, LocalizationController localization,
        List<object> observations, Action<bool, string> require)
    {
        var retainedBinding = await CheckNativeRetainedAsync(mount, localization, observations);
        using var owned = new TableLocalizationProbe(localization, true);
        using var headersOnly = new TableLocalizationProbe(localization, false);
        mount.Children.Add(owned._host);
        mount.Children.Add(headersOnly._host);
        try
        {
            await WaitForAsync(() => owned._key.IsLoaded && headersOnly._key.IsLoaded);
            owned.Observe("mounted", observations);
            headersOnly.Observe("mounted", observations);
            require(ReferenceEquals(DisplayLocalization.GetContext(owned._host), localization) &&
                    DisplayLocalization.GetContext(headersOnly._host) is null,
                "The two native tables must differ only in host localization ownership.");
            owned.PrepareSort();
            headersOnly.PrepareSort();
            await WaitForAsync(() => owned.IsSorted() && headersOnly.IsSorted());
            owned.Observe("sorted-english", observations);
            headersOnly.Observe("sorted-english", observations);
            var ownedSource = owned._items.ItemsSource;
            var headersSource = headersOnly._items.ItemsSource;
            var ownedWidths = owned.Widths();
            var headersWidths = headersOnly.Widths();
            await owned.CheckKeyboardCopyAsync("Alpha", "Beta", observations, require);
            owned.Check(ownedSource, ownedWidths, "Alpha", "Beta", require);

            localization.Language.SetLanguage("fr-FR");
            await AdvanceAsync(mount);
            owned.Observe("sorted-french", observations);
            headersOnly.Observe("sorted-french", observations);
            await headersOnly.CheckKeyboardCopyAsync("Un", "Deux", observations, require);
            owned.Check(ownedSource, ownedWidths, "Un", "Deux", require);
            headersOnly.Check(headersSource, headersWidths, "Un", "Deux", require);

            localization.Language.SetLanguage("en-US");
            await AdvanceAsync(mount);
            owned.Observe("restored-english", observations);
            headersOnly.Observe("restored-english", observations);
            owned.Check(ownedSource, ownedWidths, "Alpha", "Beta", require);
            headersOnly.Check(headersSource, headersWidths, "Alpha", "Beta", require);
            require(retainedBinding, "Native-retained unnamed headers must preserve their binding after managed collection; inspect native-retained observations.");
        }
        finally
        {
            mount.Children.Remove(owned._host);
            mount.Children.Remove(headersOnly._host);
            localization.Language.SetLanguage("en-US");
        }
        await CheckTreeAsync(mount, localization, observations, require);
    }

    /// <summary>Checks delegated native tree sorting without surrendering its flattened source, original nodes or checks.</summary>
    /// <param name="mount">The existing native probe panel.</param>
    /// <param name="localization">The borrowed English and French fixture vocabulary.</param>
    /// <param name="observations">Diagnostic state retained with the existing table probe report.</param>
    /// <param name="require">The window's counted assertion callback.</param>
    /// <returns>Completion after sorting, localization, resizing and remounting the same native tree.</returns>
    private static async Task CheckTreeAsync(Panel mount, LocalizationController localization,
        List<object> observations, Action<bool, string> require)
    {
        var host = new Grid { Height = 200 };
        var header = new Grid();
        var key = new Button { HorizontalAlignment = HorizontalAlignment.Stretch };
        var value = new Button { HorizontalAlignment = HorizontalAlignment.Stretch };
        var tree = new TreeView { SelectionMode = TreeViewSelectionMode.Single };
        var style = new Style { TargetType = typeof(TreeViewItem) };
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        tree.ItemContainerStyle = style;
        var parent = CreateTreeNode("Folder", "parent");
        var first = CreateTreeNode("B", "2");
        var second = CreateTreeNode("A", "1");
        parent.Node.Children.Add(first.Node);
        parent.Node.Children.Add(second.Node);
        parent.Node.IsExpanded = true;
        tree.RootNodes.Add(parent.Node);
        Grid[] rows = [parent.Row, first.Row, second.Row];
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(value, 1);
        Grid.SetRow(tree, 1);
        header.Children.Add(key);
        header.Children.Add(value);
        host.Children.Add(header);
        host.Children.Add(tree);
        DisplayLocalization.SetContext(host, localization);
        localization.Bind(key, ContentControl.ContentProperty, "First");
        localization.Bind(value, ContentControl.ContentProperty, "Second");
        AutomationProperties.SetAutomationId(key, "TableLocalization.Tree.Key");
        AutomationProperties.SetAutomationId(value, "TableLocalization.Tree.Value");
        AutomationProperties.SetAutomationId(tree, "TableLocalization.Tree.Rows");
        FileTableBehavior.SetSortProperty(key, "DisplayName");
        FileTableBehavior.SetSortProperty(value, "Kind");
        FileTableBehavior.SetHeader(host, header);
        FileTableBehavior.SetTreeView(host, tree);
        FileTableBehavior.SetIsEnabled(host, true);
        var requests = new List<(string Property, bool Ascending)>();
        FileTableBehavior.SetSortRequestedHandler(host, (property, ascending) =>
        {
            requests.Add((property, ascending));
            if (property != "DisplayName") return false;
            var selected = tree.SelectedNode;
            parent.Node.Children.Clear();
            parent.Node.Children.Add(ascending ? second.Node : first.Node);
            parent.Node.Children.Add(ascending ? first.Node : second.Node);
            tree.SelectedNode = selected;
            return true;
        }, currentProperty: "Kind", ascending: false);
        try
        {
            RequireTreeProjectionRejected(() => FileTableBehavior.SetSource(host, new object[] { first.Node }), require);
            RequireTreeProjectionRejected(() => FileTableBehavior.SetRowFilter(host, _ => true), require);
            mount.Children.Add(host);
            await WaitForAsync(() => tree.IsLoaded && rows.All(row => row.ActualWidth > 0));
            var native = NativeDescendants(tree).OfType<ListViewBase>().Single();
            var flattened = native.ItemsSource;
            require(flattened is not null, "The mounted tree must expose its own native flattened source.");
            require(key.Content as string == "Alpha" && value.Content as string == "Beta ▼",
                "The initial delegated sort state must decorate the existing localized header.");
            tree.SelectedNode = first.Node;
            Toggle(first.Check);
            await WaitForAsync(() => first.Check.IsChecked == true);
            RequireTreeProjectionRejected(() => FileTableBehavior.SetSource(host, new object[] { second.Node }), require);
            RequireTreeProjectionRejected(() => FileTableBehavior.SetRowFilter(host, null), require);
            Observe("mounted");
            await CheckKeyboardCopyAsync(second.Check, localization,
                [(0, "Alpha", "A"), (1, "Beta", "1")], observations, require);
            CheckOwnership();
            var metadata = second.Row.Children.OfType<TextBlock>().Single();
            try
            {
                metadata.Text = string.Empty;
                await CheckKeyboardCopyAsync(second.Check, localization, [(0, "Alpha", "A")], observations, require);
                metadata.Text = "1";
                second.Check.Content = null;
                await CheckKeyboardCopyAsync(second.Check, localization, [(1, "Beta", "1")], observations, require);
            }
            finally
            {
                metadata.Text = "1";
                second.Check.Content = "A";
            }
            CheckOwnership();

            Invoke(key);
            await WaitForAsync(() => requests.Count == 1);
            require(requests[0] == ("DisplayName", true) && ReferenceEquals(parent.Node.Children[0], second.Node) &&
                    ReferenceEquals(parent.Node.Children[1], first.Node),
                "An accepted header request must reorder only the owner's original sibling nodes.");
            require(key.Content as string == "Alpha ▲" && value.Content as string == "Beta",
                "Only the accepted delegated sort may update the header glyph.");
            CheckOwnership();

            Invoke(value);
            await WaitForAsync(() => requests.Count == 2);
            require(requests[1] == ("Kind", true) && key.Content as string == "Alpha ▲" && value.Content as string == "Beta" &&
                    ReferenceEquals(parent.Node.Children[0], second.Node),
                "A rejected delegated request must retain the accepted glyph, direction and sibling order.");
            CheckOwnership();

            header.ColumnDefinitions[0].Width = new GridLength(256);
            await AdvanceAsync(mount);
            await WaitForAsync(() => TreeColumnsAligned(header, rows));
            Observe("resized-ascending");
            require(TreeColumnsAligned(header, rows),
                "The parent and both indented child rows must align their second column with the resized header.");
            Invoke(key);
            await WaitForAsync(() => requests.Count == 3);
            require(requests[2] == ("DisplayName", false) && ReferenceEquals(parent.Node.Children[0], first.Node) &&
                    ReferenceEquals(parent.Node.Children[1], second.Node),
                "The next accepted request must reverse the last accepted direction, ignoring the rejected request.");
            var widths = header.ColumnDefinitions.Select(column => column.Width).ToArray();
            localization.Language.SetLanguage("fr-FR");
            await AdvanceAsync(mount);
            Observe("sorted-french");
            require(key.Content as string == "Un ▼" && value.Content as string == "Deux" && requests.Count == 3,
                "A language change must localize tree headers without sorting or losing the accepted direction.");
            await CheckKeyboardCopyAsync(second.Check, localization,
                [(0, "Un", "A"), (1, "Deux", "1")], observations, require);
            CheckOwnership();

            mount.Children.Remove(host);
            await WaitForAsync(() => !host.IsLoaded);
            localization.Language.SetLanguage("en-US");
            mount.Children.Add(host);
            await WaitForAsync(() => host.IsLoaded && key.Content as string == "Alpha ▼");
            await AdvanceAsync(mount);
            Observe("remounted-english");
            require(value.Content as string == "Beta" && header.ColumnDefinitions.Select(column => column.Width).SequenceEqual(widths),
                "Remount must restore localized tree captions and retain the user's column widths.");
            CheckOwnership();
            Invoke(key);
            await WaitForAsync(() => requests.Count >= 4);
            await AdvanceAsync(mount);
            require(requests.Count == 4 && requests[3] == ("DisplayName", true) && key.Content as string == "Alpha ▲",
                "Remount must attach exactly one delegated header handler and retain its direction state.");
            CheckOwnership();
            await WaitForAsync(() => TreeColumnsAligned(header, rows));
            Observe("remounted-sorted");
            FileTableBehavior.SetIsEnabled(host, false);
            Invoke(key);
            await AdvanceAsync(mount);
            require(requests.Count == 4 && ReferenceEquals(native.ItemsSource, flattened),
                "Disabling tree table behavior must release header callbacks without replacing the native flattened source.");

            // Check native ownership and original node, row, selection and check references after each interaction.
            // <summary>Checks that table interactions retain the native flattened source, expanded nodes, content, selection and independent check states.</summary>
            void CheckOwnership()
            {
                require(ReferenceEquals(native.ItemsSource, flattened) && ReferenceEquals(tree.RootNodes[0], parent.Node) &&
                        parent.Node.Children.Count == 2 && parent.Node.IsExpanded && ReferenceEquals(tree.SelectedNode, first.Node) &&
                        ReferenceEquals(parent.Node.Content, parent.Row) && ReferenceEquals(first.Node.Content, first.Row) &&
                        ReferenceEquals(second.Node.Content, second.Row) && first.Check.IsChecked == true &&
                        second.Check.IsChecked == false && parent.Check.IsChecked == false,
                    "Tree tables must preserve native flattened source, expansion, original nodes, content, selected node and independent checks.");
            }

            // <summary>Records real native identities and column geometry without presenting compilation as native acceptance.</summary>
            // <param name="stage">The bounded tree-table scenario stage.</param>
            void Observe(string stage)
            {
                observations.Add(new
                {
                    table = "explicit-tree", stage,
                    requests = requests.Select(request => new { request.Property, request.Ascending }).ToArray(),
                    nativeSourceRetained = ReferenceEquals(native.ItemsSource, flattened),
                    selectedOriginal = ReferenceEquals(tree.SelectedNode, first.Node),
                    firstChecked = first.Check.IsChecked, secondChecked = second.Check.IsChecked,
                    firstContent = key.Content?.ToString(), secondContent = value.Content?.ToString(),
                    headerBoundary = header.ColumnDefinitions[0].ActualWidth,
                    rowBoundaries = rows.Select(row => row.Children.OfType<TextBlock>().Single()
                        .TransformToVisual(header).TransformPoint(new Point()).X).ToArray(),
                    aligned = TreeColumnsAligned(header, rows)
                });
            }
        }
        finally
        {
            FileTableBehavior.SetIsEnabled(host, false);
            mount.Children.Remove(host);
            localization.Language.SetLanguage("en-US");
        }
    }

    /// <summary>Requests metadata from an unselected list row without changing its source or preview selection.</summary>
    /// <param name="first">The localized first column caption without its sort glyph.</param>
    /// <param name="second">The localized second column caption.</param>
    /// <param name="observations">The existing report's bounded observations.</param>
    /// <param name="require">The existing counted assertion callback.</param>
    /// <returns>Completion after the native menu is inspected and dismissed.</returns>
    private async Task CheckKeyboardCopyAsync(string first, string second, List<object> observations, Action<bool, string> require)
    {
        _items.ScrollIntoView(_rows[1]);
        await WaitForAsync(() => _items.ContainerFromItem(_rows[1]) is ListViewItem { IsLoaded: true });
        await CheckKeyboardCopyAsync((FrameworkElement)_items.ContainerFromItem(_rows[1]), _localization,
            [(0, first, "A"), (1, second, "1")], observations, require);
    }

    /// <summary>Inspects one actual positionless context gesture's metadata submenu without writing to the clipboard.</summary>
    /// <param name="target">The current unselected row container or native child checkbox.</param>
    /// <param name="localization">The borrowed live display vocabulary.</param>
    /// <param name="expected">Visible nonempty textual columns and their exact captured values.</param>
    /// <param name="observations">The report's bounded observations.</param>
    /// <param name="require">The existing counted assertion callback.</param>
    /// <returns>Completion after inspecting and closing the single native menu.</returns>
    private static async Task CheckKeyboardCopyAsync(FrameworkElement target, LocalizationController localization,
        (int Index, string Caption, string Value)[] expected, List<object> observations, Action<bool, string> require)
    {
        var root = target.XamlRoot ?? throw new InvalidOperationException("The keyboard Copy target is not mounted.");
        bool? hasPosition = null;
        TypedEventHandler<UIElement, ContextRequestedEventArgs> observer = (sender, args) =>
            hasPosition = args.TryGetPosition(target, out _);
        target.AddHandler(UIElement.ContextRequestedEvent, observer, true);
        try
        {
            require(VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count == 0,
                "A keyboard Copy probe must start without another native popup.");
            var peer = FrameworkElementAutomationPeer.CreatePeerForElement(target)
                ?? throw new InvalidOperationException("The keyboard Copy target has no native automation peer.");
            peer.ShowContextMenu();
            await WaitForAsync(() => VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0);
            await AdvanceAsync(target);
            var menus = VisualTreeHelper.GetOpenPopupsForXamlRoot(root)
                .Where(popup => popup.Child is not null)
                .SelectMany(popup => NativeDescendants(popup.Child!)).OfType<MenuFlyoutPresenter>().ToArray();
            var items = menus.Length == 1 ? menus[0].Items.OfType<MenuFlyoutItemBase>().ToArray() : [];
            var copyCaption = SharedStrings.Create(localization.Language.Culture, localization.Language.IsPseudoLocalized)
                .GetString("Table.Copy");
            observations.Add(new
            {
                table = "keyboard-copy", language = localization.Language.Culture.Name,
                target = AutomationProperties.GetAutomationId(target), hasPosition, menus = menus.Length,
                columns = items.OfType<MenuFlyoutSubItem>().SelectMany(item => item.Items).OfType<MenuFlyoutItem>()
                    .Select(item => new { item.Text, id = AutomationProperties.GetAutomationId(item), value = AutomationProperties.GetHelpText(item) }).ToArray()
            });
            require(hasPosition == false && menus.Length == 1 && items.Length == 1 && IsKeyboardCopy(items[0], copyCaption, expected),
                "Keyboard Copy must expose one submenu with localized column names, stable IDs and exact nonempty textual values.");
        }
        finally
        {
            target.RemoveHandler(UIElement.ContextRequestedEvent, observer);
            foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(root)) popup.IsOpen = false;
            await WaitForAsync(() => VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count == 0);
        }
    }

    /// <summary>Checks native keyboard metadata menu objects shared by the standalone and composed gallery probes.</summary>
    /// <param name="item">The table's single root menu entry.</param>
    /// <param name="caption">The localized Copy caption.</param>
    /// <param name="expected">The named schema columns and exact captured values.</param>
    /// <returns>Whether the submenu contains precisely the expected named metadata entries.</returns>
    internal static bool IsKeyboardCopy(MenuFlyoutItemBase item, string caption,
        (int Index, string Caption, string Value)[] expected) =>
        item is MenuFlyoutSubItem copy && copy.Text == caption &&
        AutomationProperties.GetAutomationId(copy) == "Table.Copy.Columns" && copy.Items.Count == expected.Length &&
        copy.Items.Zip(expected).All(pair => pair.First is MenuFlyoutItem column && column.Text == pair.Second.Caption &&
            AutomationProperties.GetAutomationId(column) == "Table.Copy.Column." + pair.Second.Index &&
            AutomationProperties.GetHelpText(column) == pair.Second.Value);

    /// <summary>Builds one native tree node with a marked schema Grid and an independent real checkbox.</summary>
    /// <param name="name">The deterministic first-column fixture caption.</param>
    /// <param name="kind">The deterministic second-column fixture caption.</param>
    /// <returns>The exact original node, schema row and check retained across sibling reordering.</returns>
    private static (TreeViewNode Node, Grid Row, CheckBox Check) CreateTreeNode(string name, string kind)
    {
        var row = new Grid { MinHeight = 32 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var check = new CheckBox { Content = name };
        var value = new TextBlock { Text = kind, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAutomationId(check, "TableLocalization.Tree.Check." + name);
        AutomationProperties.SetName(check, name);
        Grid.SetColumn(value, 1);
        row.Children.Add(check);
        row.Children.Add(value);
        FileTableBehavior.SetIsRow(row, true);
        return (new TreeViewNode { Content = row }, row, check);
    }

    /// <summary>Requires a flat projection API to reject explicit tree mode before changing its native source.</summary>
    /// <param name="action">The prohibited source or filter request.</param>
    /// <param name="require">The existing counted assertion callback.</param>
    private static void RequireTreeProjectionRejected(Action action, Action<bool, string> require)
    {
        var rejected = false;
        try { action(); }
        catch (InvalidOperationException) { rejected = true; }
        require(rejected, "Explicit tree tables must reject shared flat-source and row-filter replacement.");
    }

    /// <summary>Measures the second cell's actual header-relative position, including native parent or child indentation.</summary>
    /// <param name="header">The mounted native header Grid.</param>
    /// <param name="rows">The three original realized schema rows.</param>
    /// <returns>Whether all realized boundaries agree within one device-independent pixel.</returns>
    private static bool TreeColumnsAligned(Grid header, Grid[] rows) => header.ActualWidth > 0 &&
        rows.All(row => row.ActualWidth > 0 && Math.Abs(row.Children.OfType<TextBlock>().Single()
            .TransformToVisual(header).TransformPoint(new Point()).X - header.ColumnDefinitions[0].ActualWidth) <= 1);

    /// <summary>Walks the existing visual tree to inspect the TreeView's native flattened ListView.</summary>
    /// <param name="root">The mounted native subtree.</param>
    /// <returns>The root and its original visual descendants without changing their parentage.</returns>
    private static IEnumerable<DependencyObject> NativeDescendants(DependencyObject root)
    {
        yield return root;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            foreach (var descendant in NativeDescendants(VisualTreeHelper.GetChild(root, index)))
                yield return descendant;
    }

    /// <summary>Toggles the existing native checkbox without physical pointer or keyboard input.</summary>
    /// <param name="check">The mounted original checkbox.</param>
    private static void Toggle(CheckBox check)
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(check)
            ?? throw new InvalidOperationException("The mounted tree checkbox has no native automation peer.");
        if (peer.GetPattern(PatternInterface.Toggle) is not IToggleProvider toggle)
            throw new InvalidOperationException("The mounted tree checkbox has no native Toggle provider.");
        toggle.Toggle();
    }

    /// <summary>Detaches the mounted behavior while leaving controller disposal to the probe window.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        FileTableBehavior.SetIsEnabled(_host, false);
    }

    /// <summary>Sets a session width and selected source row, then invokes the native sortable header.</summary>
    private void PrepareSort()
    {
        _header.ColumnDefinitions[0].Width = new GridLength(192);
        _items.SelectedItem = _rows[0];
        Invoke(_key);
    }

    /// <summary>Invokes the actual mounted button's automation provider without changing physical focus or input.</summary>
    /// <param name="button">The mounted sortable header.</param>
    private static void Invoke(Button button)
    {
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(button)
            ?? throw new InvalidOperationException("The mounted header has no native automation peer.");
        if (peer.GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke)
            throw new InvalidOperationException("The mounted header has no native Invoke provider.");
        invoke.Invoke();
    }

    /// <summary>Checks an unnamed native-retained caption before table registration can root its managed wrapper.</summary>
    /// <param name="mount">The mounted fixture parent.</param>
    /// <param name="localization">The existing language owner.</param>
    /// <param name="observations">Diagnostic values retained even when binding lookup fails.</param>
    /// <returns>Whether both property lookups and native caption refresh survive collection.</returns>
    private static async Task<bool> CheckNativeRetainedAsync(Panel mount, LocalizationController localization,
        List<object> observations)
    {
        var fixture = CreateNativeRetained(localization);
        mount.Children.Add(fixture.Host);
        try
        {
            await WaitForAsync(() => fixture.Host.IsLoaded);
#pragma warning disable S1215 // This opt-in regression deliberately exercises native retention across managed collection.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
#pragma warning restore S1215
            await AdvanceAsync(mount);
            var survived = fixture.Original.TryGetTarget(out var original);
            var key = (Button)fixture.Header.Children[0];
            var fresh = ContentControl.ContentProperty;
            var retained = localization.Resolve(key, fixture.Property, "<missing>");
            var reacquired = localization.Resolve(key, fresh, "<missing>");
            observations.Add(new
            {
                table = "native-retained", stage = "collected-before-enable", wrapperCollected = !survived,
                sameWrapper = survived && ReferenceEquals(original, key),
                hostOwner = ReferenceEquals(DisplayLocalization.GetContext(fixture.Host), localization),
                headerOwner = ReferenceEquals(DisplayLocalization.GetContext(key), localization),
                samePropertyWrapper = ReferenceEquals(fixture.Property, fresh),
                retainedProperty = retained, freshProperty = reacquired, content = key.Content?.ToString()
            });
            localization.Language.SetLanguage("fr-FR");
            await AdvanceAsync(mount);
            var translated = key.Content?.ToString();
            observations.Add(new
            {
                table = "native-retained", stage = "enabled-french", wrapperCollected = !survived,
                retainedProperty = localization.Resolve(key, fixture.Property, "<missing>"),
                freshProperty = localization.Resolve(key, ContentControl.ContentProperty, "<missing>"),
                content = translated
            });
            return retained == "Alpha" && reacquired == "Alpha" && translated == "Un";
        }
        finally
        {
            mount.Children.Remove(fixture.Host);
            localization.Language.SetLanguage("en-US");
        }
    }

    /// <summary>Leaves the unnamed caption owned only by native parenting and its weak binding before returning.</summary>
    /// <param name="localization">The explicit host and caption owner.</param>
    /// <returns>Native parents, a weak original wrapper and the dependency property used for registration.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Grid Host, Grid Header, WeakReference<Button> Original, DependencyProperty Property)
        CreateNativeRetained(LocalizationController localization)
    {
        var host = new Grid { Height = 120 };
        var header = new Grid();
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var key = new Button();
        var property = ContentControl.ContentProperty;
        localization.Bind(key, property, "First");
        AutomationProperties.SetAutomationId(key, "TableLocalization.NativeRetained.Key");
        FileTableBehavior.SetSortProperty(key, "Length");
        header.Children.Add(key);
        host.Children.Add(header);
        DisplayLocalization.SetContext(host, localization);
        return (host, header, new WeakReference<Button>(key), property);
    }

    /// <summary>Checks the original reference row identities through the actual sorted view.</summary>
    /// <returns>Whether native sorting placed the A row before B without replacing either source row.</returns>
    private bool IsSorted() => _items.ItemsSource is IList { Count: 2 } source &&
        ReferenceEquals(source[0], _rows[1]) && ReferenceEquals(source[1], _rows[0]);

    /// <summary>Snapshots authored widths rather than transient measured widths during layout.</summary>
    /// <returns>Both retained GridLength values, including the fluid column's unit.</returns>
    private GridLength[] Widths() => _header.ColumnDefinitions.Select(column => column.Width).ToArray();

    /// <summary>Records context and property-identity lookup independently of final caption assertions.</summary>
    /// <param name="stage">The bounded scenario stage.</param>
    /// <param name="observations">The report-owned observation collection.</param>
    private void Observe(string stage, List<object> observations)
    {
        var freshProperty = ContentControl.ContentProperty;
        observations.Add(new
        {
            table = _name, stage,
            hostOwner = ReferenceEquals(DisplayLocalization.GetContext(_host), _localization),
            headerOwner = ReferenceEquals(DisplayLocalization.GetContext(_key), _localization),
            samePropertyWrapper = ReferenceEquals(_contentProperty, freshProperty),
            retainedProperty = _localization.Resolve(_key, _contentProperty, "<missing>"),
            freshProperty = _localization.Resolve(_key, freshProperty, "<missing>"),
            firstContent = _key.Content?.ToString(), secondContent = _value.Content?.ToString(),
            sorted = IsSorted(), selectedOriginal = ReferenceEquals(_items.SelectedItem, _rows[0]),
            widths = Widths().Select(width => new { width.Value, unit = width.GridUnitType.ToString() }).ToArray()
        });
    }

    /// <summary>Requires localized decorated captions while the existing view, selection and widths remain intact.</summary>
    /// <param name="source">The original native sorted projection.</param>
    /// <param name="widths">Widths captured after sorting and before changing language.</param>
    /// <param name="first">Expected localized sorted caption without its indicator.</param>
    /// <param name="second">Expected localized unsorted caption.</param>
    /// <param name="require">The window's counted assertion callback.</param>
    private void Check(object source, GridLength[] widths, string first, string second, Action<bool, string> require)
    {
        require(_key.Content as string == first + " ▲" && _value.Content as string == second,
            _name + ": language changes must refresh both captions while retaining the sort indicator.");
        require(ReferenceEquals(_items.ItemsSource, source) && IsSorted() &&
                ReferenceEquals(_items.SelectedItem, _rows[0]),
            _name + ": language changes must retain the same sorted view, original rows and selected source row.");
        require(Widths().SequenceEqual(widths), _name + ": language changes must retain user column widths and units.");
    }

    /// <summary>Waits for bounded native load or automation dispatch without taking physical input.</summary>
    /// <param name="condition">The native state expected to settle on the owning UI thread.</param>
    /// <returns>Completion when the condition is true; failure after five seconds.</returns>
    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline) throw new TimeoutException("The native table probe did not settle.");
            await Task.Delay(20);
        }
    }

    /// <summary>Allows queued native language callbacks and layout to finish before observing the same controls.</summary>
    /// <param name="mount">The existing native fixture parent.</param>
    /// <returns>Completion after a dispatcher callback and explicit layout update.</returns>
    private static async Task AdvanceAsync(FrameworkElement mount)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!mount.DispatcherQueue.TryEnqueue(() => completion.TrySetResult()))
            throw new InvalidOperationException("The native table dispatcher is shutting down.");
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        mount.UpdateLayout();
    }
}
