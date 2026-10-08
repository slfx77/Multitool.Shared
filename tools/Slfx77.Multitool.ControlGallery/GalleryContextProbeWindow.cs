// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.ControlGallery.Rendering;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Tables;
using Windows.Foundation;
using Windows.Graphics;
using WinRT.Interop;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>
///     Exercises List-mode thumbnail requests and the composed item context menu of a gallery whose List view is a
///     shared sortable table.
/// </summary>
/// <remarks>
///     The default route raises keyboard-equivalent gestures through each container's automation peer and uses no
///     physical input. The opt-in physical route also moves the real pointer and presses real keys in this foreground
///     window, which the pointer, table Copy and Shift+F10 cases need; run it only in an announced session that nobody
///     is using. An external harness imposes the process timeout.
/// </remarks>
internal sealed class GalleryContextProbeWindow : Window, IAsyncDisposable
{
    private const int TileCount = 240;
    private const double MenuSlack = 24;
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    private static readonly string CopyCaption = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))
        .GetString("Table.Copy");

    private readonly ThumbnailGallery _gallery = new();
    private readonly Grid _header = new();
    private readonly Button _kindHeader = new() { Content = "Kind" };
    private readonly Button _nameHeader = new() { Content = "Name" };
    private readonly List<bool> _observed = [];
    private readonly TypedEventHandler<UIElement, ContextRequestedEventArgs> _observer;
    private readonly bool _physicalInput;
    private readonly List<ThumbnailContextRequestedEventArgs> _raised = [];
    private readonly string _receipt;
    private readonly Dictionary<ThumbnailTile, int> _requests = new(ReferenceEqualityComparer.Instance);
    private readonly Grid _root = new();
    private readonly Grid _tableHost = new();
    private bool _addCommands = true;
    private int _checks;
    private MenuFlyoutItemBase[] _commands = [];
    private List<GalleryContextProbeTile> _current = CreateTiles("Asset");
    private int _failures;
    private bool _released;

    /// <summary>Reserves new evidence and mounts the production gallery as a shared table in List mode.</summary>
    /// <param name="receipt">A new JSON-lines file in an existing directory; no existing file is overwritten.</param>
    /// <param name="physicalInput">Whether to also run the cases that need real pointer and keyboard input.</param>
    public GalleryContextProbeWindow(string receipt, bool physicalInput)
    {
        _receipt = Path.GetFullPath(receipt);
        File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read).Dispose();
        _physicalInput = physicalInput;
        _observer = OnObservedContextRequested;
        BuildHeader();
        _gallery.ViewMode = BrowserViewMode.List;
        _gallery.ListHeader = _header;
        _gallery.ListItemTemplate = CreateRowTemplate();
        _gallery.ThumbnailRequested += OnThumbnailRequested;
        _gallery.ItemsView.ContainerContentChanging += OnRowContentChanging;
        // Observes after the gallery's own handler, including gestures that it marked handled.
        _gallery.ItemsView.AddHandler(UIElement.ContextRequestedEvent, _observer, true);
        _tableHost.Children.Add(_gallery);
        FileTableBehavior.SetHeader(_tableHost, _header);
        FileTableBehavior.SetItemsView(_tableHost, _gallery.ItemsView);
        FileTableBehavior.SetIsEnabled(_tableHost, true);
        FileTableBehavior.SetSource(_tableHost, _current);
        _root.Children.Add(_tableHost);
        Content = _root;
        Title = "Gallery context probe";
        AppWindow.Resize(new SizeInt32(760, 560));
        _root.Loaded += OnLoaded;
    }

    /// <summary>Runs every case once the window has a real dispatcher and XAML root, then closes.</summary>
    /// <param name="sender">The mounted fixture root.</param>
    /// <param name="args">The initial native loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        var completed = false;
        try
        {
            await RunListRequestCasesAsync();
            await RunAutomationContextCasesAsync();
            if (_physicalInput) await RunPhysicalContextCasesAsync();
            await RunDisposalCasesAsync();
            completed = true;
        }
        catch (Exception error)
        {
            _failures++;
            Record("failure", false, error.ToString());
        }
        finally
        {
            await DisposeAsync();
            Record("completed", completed && _failures == 0,
                string.Create(CultureInfo.InvariantCulture, $"checks={_checks}; failures={_failures}; physicalInput={_physicalInput}"));
            Close();
        }
    }

    /// <summary>Releases the probe's subscriptions, the shared table and the gallery; repeated calls do nothing.</summary>
    /// <returns>Completion after synchronous native retirement.</returns>
    public ValueTask DisposeAsync()
    {
        if (_released) return ValueTask.CompletedTask;
        _released = true;
        _root.Loaded -= OnLoaded;
        _gallery.ThumbnailRequested -= OnThumbnailRequested;
        _gallery.ItemContextRequested -= OnItemContextRequested;
        _gallery.ItemsView.ContainerContentChanging -= OnRowContentChanging;
        _gallery.ItemsView.RemoveHandler(UIElement.ContextRequestedEvent, _observer);
        FileTableBehavior.SetIsEnabled(_tableHost, false);
        _gallery.Dispose();
        _root.Children.Clear();
        return ValueTask.CompletedTask;
    }

    /// <summary>Checks that List mode requests nothing by default, and requests, releases and re-realizes on demand.</summary>
    /// <returns>Completion after ten checks.</returns>
    private async Task RunListRequestCasesAsync()
    {
        _nameHeader.Focus(FocusState.Programmatic);
        await WaitUntilAsync(() => PanelTiles().Count > 0);
        await SettleAsync();
        Check("list-flag-default-off", !_gallery.RequestsThumbnailsInList);
        Check("list-flag-off-requests-nothing", _requests.Count == 0 && PanelTiles().Count > 0 &&
                                                _current.TrueForAll(tile => !tile.IsRealized), Describe());

        _gallery.RequestsThumbnailsInList = true;
        await SettleAsync();
        var before = PanelTiles();
        Check("list-toggle-on-requests-each-realized-row-once", RequestedOncePerRealized(before), Describe());

        await ScrollToAsync(true);
        var after = PanelTiles();
        var pinned = PinnedTiles();
        var departed = before.Except<ThumbnailTile>(after, ReferenceEqualityComparer.Instance)
            .Where(tile => !pinned.Contains(tile)).ToList();
        var arrived = after.Except<ThumbnailTile>(before, ReferenceEqualityComparer.Instance).ToList();
        Check("list-recycle-releases-departed-rows",
            departed.Count > 0 && departed.TrueForAll(tile => !tile.IsRealized),
            string.Create(CultureInfo.InvariantCulture, $"departed={departed.Count}; {Describe()}"));
        Check("list-scroll-requests-arrivals-once", arrived.Count > 0 &&
                                                    arrived.TrueForAll(tile => tile.IsRealized && Requests(tile) == 1),
            string.Create(CultureInfo.InvariantCulture, $"arrived={arrived.Count}; {Describe()}"));

        _gallery.RequestsThumbnailsInList = false;
        Check("list-toggle-off-releases-every-row", _current.TrueForAll(tile => !tile.IsRealized), Describe());
        var total = TotalRequests();
        await ScrollToAsync(false);
        Check("list-flag-off-scroll-requests-nothing", TotalRequests() == total &&
                                                       _current.TrueForAll(tile => !tile.IsRealized), Describe());

        _requests.Clear();
        _gallery.ViewMode = BrowserViewMode.Thumbnails;
        await SettleAsync();
        Check("thumbnails-request-each-realized-tile-once", RequestedOncePerRealized(PanelTiles()), Describe());
        total = TotalRequests();
        _gallery.ViewMode = BrowserViewMode.List;
        var releasedOnEntry = _current.TrueForAll(tile => !tile.IsRealized);
        await SettleAsync();
        Check("list-entry-with-flag-off-releases-and-requests-nothing", releasedOnEntry && TotalRequests() == total,
            Describe());

        _gallery.ViewMode = BrowserViewMode.Thumbnails;
        await SettleAsync();
        _gallery.RequestsThumbnailsInList = true;
        _requests.Clear();
        _gallery.ViewMode = BrowserViewMode.List;
        await SettleAsync();
        Check("list-entry-with-flag-on-requests-each-row-once", RequestedOncePerRealized(PanelTiles()), Describe());
        _gallery.RequestsThumbnailsInList = false;
    }

    /// <summary>Checks the composed menu, its admission rules and unchanged state through automation-peer gestures.</summary>
    /// <returns>Completion after eighteen checks, or one when the platform raises no automation gesture.</returns>
    private async Task RunAutomationContextCasesAsync()
    {
        await ScrollToAsync(false);
        _gallery.ItemsView.SelectedItem = _current[0];
        var target = await ContainerAsync(_current[2]);
        var gesture = await GestureAsync(() => ShowContextMenuAsync(target), false);
        if (!Check("automation-gesture-reaches-item-view", gesture.Reached,
                "AutomationPeer.ShowContextMenu raised no ContextRequested; the automation cases cannot run.")) return;
        Check("automation-no-subscriber-opens-nothing", gesture.Menus == 0 && !gesture.Handled);

        _gallery.ItemContextRequested += OnItemContextRequested;
        await CheckAutomationMenuAsync("list", BrowserViewMode.List, true);
        _gallery.ViewMode = BrowserViewMode.Thumbnails;
        await SettleAsync();
        await CheckAutomationMenuAsync("thumbnails", BrowserViewMode.Thumbnails, false);
        _gallery.ViewMode = BrowserViewMode.List;
        await SettleAsync();

        _addCommands = false;
        target = await ContainerAsync(_current[2]);
        gesture = await GestureAsync(() => ShowContextMenuAsync(target), false);
        Check("empty-commands-open-nothing", gesture.Raised == 1 && gesture.Menus == 0 && !gesture.Handled);
        _addCommands = true;

        var retired = await ContainerAsync(_current[3]);
        gesture = await GestureAsync(() =>
        {
            // Replace the table's source, then raise on the old container before native recycling runs.
            _current = CreateTiles("Replacement");
            FileTableBehavior.SetSource(_tableHost, _current);
            return ShowContextMenuAsync(retired);
        }, false);
        Check("replaced-source-raises-nothing", gesture.Raised == 0 && gesture.Menus == 0,
            string.Create(CultureInfo.InvariantCulture, $"raised={gesture.Raised}; menus={gesture.Menus}"));
        await SettleAsync();
        _gallery.ItemsView.SelectedItem = _current[0];
        target = await ContainerAsync(_current[3]);
        gesture = await GestureAsync(() => ShowContextMenuAsync(target), true);
        Check("replacement-current-tile-raises", gesture.Raised == 1 && gesture.Menus == 1 &&
                                                 ReferenceEquals(_raised[^1].Tile, _current[3]));

        await CheckRecycledContainerAsync();
    }

    /// <summary>Checks one automation gesture's menu, arguments, placement, names and unchanged state in one mode.</summary>
    /// <param name="prefix">The receipt prefix naming the presentation.</param>
    /// <param name="mode">The expected presentation in the raised arguments.</param>
    /// <param name="full">Whether to record the List-only handled, placement and accessible-name checks.</param>
    /// <returns>Completion after seven List checks or four Thumbnail checks.</returns>
    private async Task CheckAutomationMenuAsync(string prefix, BrowserViewMode mode, bool full)
    {
        var tile = _current[2];
        var target = await ContainerAsync(tile);
        var state = State();
        var gesture = await GestureAsync(() => ShowContextMenuAsync(target), true);
        Check(prefix + "-automation-one-menu", gesture.Menus == 1,
            string.Create(CultureInfo.InvariantCulture, $"menus={gesture.Menus}"));
        Check(prefix + "-automation-arguments", gesture.Raised == 1 && ReferenceEquals(_raised[^1].Tile, tile) &&
                                                _raised[^1].ViewMode == mode);
        Check(prefix + "-automation-commands-without-copy", IsCommands(gesture.Items),
            string.Create(CultureInfo.InvariantCulture, $"items={gesture.Items.Count}"));
        if (full)
        {
            Check(prefix + "-automation-handled", gesture.Handled);
            Check(prefix + "-automation-beside-container", Touches(gesture.Bounds, ElementBounds(target)),
                string.Create(CultureInfo.InvariantCulture, $"menu={gesture.Bounds}; container={ElementBounds(target)}"));
            Check(prefix + "-automation-accessible-names", HasNames(gesture.Items));
        }

        Check(prefix + "-automation-state-unchanged", State() == state);
    }

    /// <summary>Checks that a container recycled away from a tile never reports that tile.</summary>
    /// <returns>Completion after two checks.</returns>
    private async Task CheckRecycledContainerAsync()
    {
        var tile = _current[2];
        var container = await ContainerAsync(tile);
        _nameHeader.Focus(FocusState.Programmatic);
        await ScrollToAsync(true);
        var holds = _gallery.ItemsView.ItemFromContainer(container);
        Check("recycled-container-rebound", !ReferenceEquals(holds, tile),
            "The fixture container was not recycled, so the stale-tile case would be vacuous.");
        var raised = _raised.Count;
        await GestureAsync(() => ShowContextMenuAsync(container), false);
        var reports = _raised.Skip(raised).ToList();
        Check("recycled-container-never-reports-stale-tile",
            reports.TrueForAll(report => !ReferenceEquals(report.Tile, tile) && ReferenceEquals(report.Tile, holds)),
            string.Create(CultureInfo.InvariantCulture, $"raised={reports.Count}"));
        await ScrollToAsync(false);
    }

    /// <summary>Checks pointer, Shift+F10 and Menu-key gestures with real input, including the table's Copy.</summary>
    /// <returns>Completion after eleven checks, or one when the probe cannot own the foreground.</returns>
    private async Task RunPhysicalContextCasesAsync()
    {
        var handle = WindowNative.GetWindowHandle(this);
        var restore = GalleryContextProbeInput.GetCursorPosition(out var cursor);
        try
        {
            Activate();
            GalleryContextProbeInput.SetForegroundWindow(handle);
            if (!Check("physical-input-owns-foreground", await WaitUntilAsync(OwnsForeground))) return;

            var tile = _current[1];
            var (_, name, kind) = await RowAsync(tile);
            _gallery.ItemContextRequested -= OnItemContextRequested;
            var gesture = await GestureAsync(() => RightClickAsync(kind), true);
            Check("list-pointer-without-subscriber-opens-table-copy-only", gesture.Raised == 0 && gesture.Menus == 1 &&
                gesture.Items.Count == 1 && IsTableCopy(gesture.Items[0], string.Empty));
            _gallery.ItemContextRequested += OnItemContextRequested;

            var state = State();
            var point = CellPoint(kind);
            gesture = await GestureAsync(() => RightClickAsync(kind), true);
            Check("list-pointer-one-menu", gesture.Menus == 1, string.Create(CultureInfo.InvariantCulture, $"menus={gesture.Menus}"));
            Check("list-pointer-commands-separator-then-cell-copy", gesture.Raised == 1 &&
                ReferenceEquals(_raised[^1].Tile, tile) && IsMerged(gesture.Items, tile.Kind));
            Check("list-pointer-at-pointer", Surrounds(gesture.Bounds, RootPoint(kind, point)),
                string.Create(CultureInfo.InvariantCulture, $"menu={gesture.Bounds}; point={RootPoint(kind, point)}"));
            Check("list-pointer-state-unchanged", State() == state);
            gesture = await GestureAsync(() => RightClickAsync(name), true);
            Check("list-pointer-name-cell-copy", gesture.Menus == 1 && IsMerged(gesture.Items, tile.DisplayName));

            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            await SettleAsync();
            var thumbnail = await ContainerAsync(tile);
            gesture = await GestureAsync(() => RightClickAsync(thumbnail), true);
            Check("thumbnails-pointer-one-menu-without-copy", gesture.Raised == 1 && gesture.Menus == 1 &&
                _raised[^1].ViewMode == BrowserViewMode.Thumbnails && IsCommands(gesture.Items));
            _gallery.ViewMode = BrowserViewMode.List;
            await SettleAsync();

            var container = await ContainerAsync(tile);
            gesture = await GestureAsync(() => PressKeyAsync(container, GalleryContextProbeInput.F10Key, true), true);
            Check("list-shift-f10-focused-container", gesture.Raised == 1 && gesture.Menus == 1 &&
                ReferenceEquals(_raised[^1].Tile, tile) && IsCommands(gesture.Items));
            Check("list-shift-f10-beside-container", Touches(gesture.Bounds, ElementBounds(container)),
                string.Create(CultureInfo.InvariantCulture, $"menu={gesture.Bounds}; container={ElementBounds(container)}"));
            gesture = await GestureAsync(() => PressKeyAsync(container, GalleryContextProbeInput.MenuKey, false), true);
            Check("list-menu-key-focused-container", gesture.Raised == 1 && gesture.Menus == 1 &&
                ReferenceEquals(_raised[^1].Tile, tile) && IsCommands(gesture.Items));
        }
        finally
        {
            if (restore) GalleryContextProbeInput.SetCursorPosition(cursor.X, cursor.Y);
        }
    }

    /// <summary>Checks that a disposed gallery opens nothing, even for a late subscriber, and returns the table's menu.</summary>
    /// <returns>Completion after one check, or two on the physical route.</returns>
    private async Task RunDisposalCasesAsync()
    {
        var target = await ContainerAsync(_current[1]);
        _gallery.Dispose();
        // A late subscriber must not revive the retired gallery's menu.
        _gallery.ItemContextRequested += OnItemContextRequested;
        var gesture = await GestureAsync(() => ShowContextMenuAsync(target), false);
        Check("disposed-gallery-opens-nothing",
            gesture.Raised == 0 && gesture.Menus == 0 && !gesture.Handled && gesture.Reached,
            string.Create(CultureInfo.InvariantCulture, $"reached={gesture.Reached}; menus={gesture.Menus}"));
        if (!_physicalInput || !OwnsForeground()) return;
        gesture = await GestureAsync(() => RightClickAsync(target), true);
        Check("disposed-gallery-returns-table-copy-only", gesture.Raised == 0 && gesture.Menus == 1 &&
            gesture.Items.Count == 1 && IsTableCopy(gesture.Items[0], string.Empty));
    }

    /// <summary>Performs one gesture and observes the raised arguments, open menus and the gesture's handled state.</summary>
    /// <param name="gesture">Raises the gesture; physical input is delivered asynchronously.</param>
    /// <param name="expectMenu">Whether to wait for a menu before the common settling interval.</param>
    /// <returns>The observation; every menu it found has been closed.</returns>
    private async Task<(int Raised, int Menus, List<MenuFlyoutItemBase> Items, Rect Bounds, bool Reached, bool Handled)>
        GestureAsync(Func<Task> gesture, bool expectMenu)
    {
        var raised = _raised.Count;
        var observed = _observed.Count;
        await gesture();
        if (expectMenu) await WaitUntilAsync(() => OpenMenus().Count > 0);
        // A second, erroneous menu gets the same opportunity to appear as an expected one.
        await Task.Delay(250);
        var menus = OpenMenus();
        var items = new List<MenuFlyoutItemBase>();
        var bounds = default(Rect);
        if (menus.Count == 1)
        {
            items.AddRange(menus[0].Items.OfType<MenuFlyoutItemBase>());
            bounds = ElementBounds(menus[0]);
        }

        var reached = _observed.Count > observed;
        var handled = _observed.Skip(observed).Any(value => value);
        await CloseMenusAsync();
        return (_raised.Count - raised, menus.Count, items, bounds, reached, handled);
    }

    /// <summary>Raises a keyboard-equivalent context gesture through the element's own automation peer.</summary>
    /// <param name="element">The realized container.</param>
    /// <returns>A completed task; the gesture is raised synchronously.</returns>
    private static Task ShowContextMenuAsync(UIElement element)
    {
        FrameworkElementAutomationPeer.CreatePeerForElement(element)?.ShowContextMenu();
        return Task.CompletedTask;
    }

    /// <summary>Right-clicks near the start of an element's text with the real pointer.</summary>
    /// <param name="element">A realized cell or container in this window.</param>
    /// <returns>Completion after the pointer has moved and both button transitions were sent.</returns>
    private async Task RightClickAsync(FrameworkElement element)
    {
        if (!OwnsForeground()) throw new InvalidOperationException("The probe window lost the foreground.");
        var (x, y) = ScreenPoint(element, CellPoint(element));
        GalleryContextProbeInput.SetCursorPosition(x, y);
        await Task.Delay(60);
        GalleryContextProbeInput.RightClick();
    }

    /// <summary>Focuses a container from the keyboard and presses a real context key.</summary>
    /// <param name="container">The realized container to focus.</param>
    /// <param name="key">F10 or the Menu key.</param>
    /// <param name="shift">Whether Shift is held.</param>
    /// <returns>Completion after focus settled and the key transitions were sent.</returns>
    private async Task PressKeyAsync(Control container, byte key, bool shift)
    {
        if (!OwnsForeground()) throw new InvalidOperationException("The probe window lost the foreground.");
        container.Focus(FocusState.Keyboard);
        await Task.Delay(60);
        GalleryContextProbeInput.PressKey(key, shift);
    }

    /// <summary>Picks a point over an element's first glyphs, so hit testing lands on the text itself.</summary>
    /// <param name="element">The cell or container.</param>
    /// <returns>A point in the element's own coordinates.</returns>
    private static Point CellPoint(FrameworkElement element) =>
        new(Math.Min(12, element.ActualWidth / 2), element.ActualHeight / 2);

    /// <summary>Converts a point in an element to physical screen pixels through the window's client origin.</summary>
    /// <param name="element">A realized element in this window.</param>
    /// <param name="local">The point in the element's coordinates.</param>
    /// <returns>The physical screen point.</returns>
    private (int X, int Y) ScreenPoint(FrameworkElement element, Point local)
    {
        var scale = element.XamlRoot.RasterizationScale;
        var point = RootPoint(element, local);
        var client = new NativeGalleryPoint();
        if (!NativeGalleryWindow.ClientToScreen(WindowNative.GetWindowHandle(this), ref client))
            throw new InvalidOperationException("The probe window's client origin is unavailable.");
        return (client.X + (int)Math.Round(point.X * scale), client.Y + (int)Math.Round(point.Y * scale));
    }

    /// <summary>Reports whether this probe's window receives real input.</summary>
    /// <returns>True when the probe owns the foreground.</returns>
    private bool OwnsForeground() =>
        GalleryContextProbeInput.GetForegroundWindow() == WindowNative.GetWindowHandle(this);

    /// <summary>Finds the realized row of a tile with its name and kind cells.</summary>
    /// <param name="tile">The current tile.</param>
    /// <returns>The container and its two cells.</returns>
    private async Task<(GridViewItem Container, TextBlock Name, TextBlock Kind)> RowAsync(ThumbnailTile tile)
    {
        var container = await ContainerAsync(tile);
        if (container.ContentTemplateRoot is not Grid { Children.Count: 2 } row ||
            row.Children[0] is not TextBlock name || row.Children[1] is not TextBlock kind)
            throw new InvalidOperationException("The probe row template did not realize.");
        return (container, name, kind);
    }

    /// <summary>Scrolls a tile into view and waits a bounded interval for its loaded container.</summary>
    /// <param name="tile">The current tile.</param>
    /// <returns>The realized native container.</returns>
    private async Task<GridViewItem> ContainerAsync(ThumbnailTile tile)
    {
        _gallery.ItemsView.ScrollIntoView(tile);
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < Deadline)
        {
            if (_gallery.ItemsView.ContainerFromItem(tile) is GridViewItem { IsLoaded: true, ActualHeight: > 0 } found)
                return found;
            await Task.Delay(30);
        }

        throw new TimeoutException("A probe tile did not realize.");
    }

    /// <summary>Lists the menu presenters currently open in this window.</summary>
    /// <returns>One presenter per open menu.</returns>
    private List<MenuFlyoutPresenter> OpenMenus()
    {
        var menus = new List<MenuFlyoutPresenter>();
        if (_root.XamlRoot is not { } root) return menus;
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(root))
            if (FindPresenter(popup.Child) is { } presenter)
                menus.Add(presenter);
        return menus;
    }

    /// <summary>Finds a menu presenter at or below a popup's child.</summary>
    /// <param name="node">The popup child, or null.</param>
    /// <returns>The first presenter in depth-first order, or null.</returns>
    private static MenuFlyoutPresenter? FindPresenter(DependencyObject? node)
    {
        if (node is null) return null;
        if (node is MenuFlyoutPresenter presenter) return presenter;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
            if (FindPresenter(VisualTreeHelper.GetChild(node, index)) is { } child)
                return child;
        return null;
    }

    /// <summary>Closes every open popup and waits a bounded interval for the menus to leave.</summary>
    /// <returns>Completion once no menu remains open or the deadline passes.</returns>
    private async Task CloseMenusAsync()
    {
        if (_root.XamlRoot is not { } root) return;
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(root)) popup.IsOpen = false;
        await WaitUntilAsync(() => OpenMenus().Count == 0);
    }

    /// <summary>Reports whether the items are exactly the subscriber's commands for the last gesture.</summary>
    /// <param name="items">The open menu's entries.</param>
    /// <returns>True for the same objects in the same order, with nothing else.</returns>
    private bool IsCommands(List<MenuFlyoutItemBase> items) =>
        items.Count == _commands.Length && items.Zip(_commands).All(pair => ReferenceEquals(pair.First, pair.Second));

    /// <summary>Reports whether the items are the commands, one separator and the table's Copy for a value.</summary>
    /// <param name="items">The open menu's entries.</param>
    /// <param name="copied">The cell text the Copy entry must name.</param>
    /// <returns>True for exactly that composition.</returns>
    private bool IsMerged(List<MenuFlyoutItemBase> items, string copied) =>
        items.Count == _commands.Length + 2 && IsCommands(items.GetRange(0, _commands.Length)) &&
        items[^2] is MenuFlyoutSeparator && IsTableCopy(items[^1], copied);

    /// <summary>Reports whether an entry is the table's localized Copy with the expected help text.</summary>
    /// <param name="item">The menu entry.</param>
    /// <param name="helpText">The copied value on a gallery-composed menu, or empty on the table's own menu.</param>
    /// <returns>True for a Copy entry with that help text.</returns>
    private static bool IsTableCopy(MenuFlyoutItemBase item, string helpText) =>
        item is MenuFlyoutItem copy && copy.Text == CopyCaption && AutomationText(copy) == helpText;

    /// <summary>Reads an entry's automation help text, which is empty when unset.</summary>
    /// <param name="item">The menu entry.</param>
    /// <returns>The help text.</returns>
    private static string AutomationText(DependencyObject item) => AutomationProperties.GetHelpText(item);

    /// <summary>Reports whether every interactive entry exposes an accessible name.</summary>
    /// <param name="items">The open menu's entries.</param>
    /// <returns>True when the menu has entries and none of its items is unnamed.</returns>
    private static bool HasNames(List<MenuFlyoutItemBase> items) =>
        items.Count > 0 && items.Where(item => item is not MenuFlyoutSeparator).All(item =>
            !string.IsNullOrEmpty(FrameworkElementAutomationPeer.CreatePeerForElement(item)?.GetName()));

    /// <summary>Snapshots the preview selection and export-check writes that a gesture must not change.</summary>
    /// <returns>The selected object and the total check writes.</returns>
    private (object? Selected, int Writes) State() =>
        (_gallery.ItemsView.SelectedItem, _current.Sum(tile => tile.CheckWrites));

    /// <summary>Reports whether every realized tile was requested exactly once and nothing else was requested.</summary>
    /// <param name="realized">The panel's current tiles.</param>
    /// <returns>True for one request per realized tile.</returns>
    private bool RequestedOncePerRealized(List<ThumbnailTile> realized)
    {
        var current = new HashSet<ThumbnailTile>(realized, ReferenceEqualityComparer.Instance);
        current.UnionWith(PinnedTiles());
        return realized.Count > 0 && realized.TrueForAll(tile => tile.IsRealized && Requests(tile) == 1) &&
               _requests.All(pair => pair.Value == 1 && current.Contains(pair.Key));
    }

    /// <summary>Reads the native panel's realized cache range as tiles.</summary>
    /// <returns>The tiles whose containers are currently realized.</returns>
    private List<ThumbnailTile> PanelTiles()
    {
        var tiles = new List<ThumbnailTile>();
        var (first, last) = _gallery.ItemsView.ItemsPanelRoot switch
        {
            ItemsStackPanel stack => (stack.FirstCacheIndex, stack.LastCacheIndex),
            ItemsWrapGrid wrap => (wrap.FirstCacheIndex, wrap.LastCacheIndex),
            _ => (-1, -1)
        };
        for (var index = Math.Max(0, first); first >= 0 && index <= last; index++)
            if (_gallery.ItemsView.ContainerFromIndex(index) is FrameworkElement container &&
                _gallery.ItemsView.ItemFromContainer(container) is ThumbnailTile tile)
                tiles.Add(tile);
        return tiles;
    }

    /// <summary>Lists tiles the native view keeps realized outside its cache range: the selection and keyboard focus.</summary>
    /// <returns>The pinned tiles.</returns>
    private HashSet<ThumbnailTile> PinnedTiles()
    {
        var pinned = new HashSet<ThumbnailTile>(ReferenceEqualityComparer.Instance);
        if (_gallery.ItemsView.SelectedItem is ThumbnailTile selected) pinned.Add(selected);
        if (_root.XamlRoot is not { } root) return pinned;
        for (var node = FocusManager.GetFocusedElement(root) as DependencyObject; node is not null;
             node = VisualTreeHelper.GetParent(node))
        {
            if (node is not GridViewItem container) continue;
            if (_gallery.ItemsView.ItemFromContainer(container) is ThumbnailTile focused) pinned.Add(focused);
            break;
        }

        return pinned;
    }

    /// <summary>Scrolls to either end and waits for realization to settle, repeating once for an estimated extent.</summary>
    /// <param name="end">True for the end, false for the top.</param>
    /// <returns>Completion after the panel settles.</returns>
    private async Task ScrollToAsync(bool end)
    {
        var scroll = FindScrollViewer(_gallery.ItemsView) ??
                     throw new InvalidOperationException("The gallery has no scroll host.");
        for (var pass = 0; pass < 2; pass++)
        {
            scroll.ChangeView(null, end ? scroll.ScrollableHeight : 0, null, true);
            await SettleAsync();
        }
    }

    /// <summary>Finds the native item view's scroll host without descending into item templates.</summary>
    /// <param name="root">The item view or one of its template parts.</param>
    /// <returns>The scroll host, or null.</returns>
    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer scroll) return scroll;
        if (root is ItemsPresenter) return null;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            if (FindScrollViewer(VisualTreeHelper.GetChild(root, index)) is { } child)
                return child;
        return null;
    }

    /// <summary>Waits until the realized range, request total and realized count stop changing.</summary>
    /// <returns>Completion after four stable observations or the deadline.</returns>
    private async Task SettleAsync()
    {
        var previous = string.Empty;
        var stable = 0;
        var elapsed = Stopwatch.StartNew();
        while (stable < 4 && elapsed.Elapsed < Deadline)
        {
            await Task.Delay(40);
            var tiles = PanelTiles();
            var current = string.Create(CultureInfo.InvariantCulture,
                $"{tiles.Count}:{(tiles.Count > 0 ? tiles[0].DisplayName : "")}:{TotalRequests()}:{RealizedCount()}");
            stable = current == previous ? stable + 1 : 0;
            previous = current;
        }
    }

    /// <summary>Polls a condition on the UI thread for a bounded interval.</summary>
    /// <param name="condition">The observation to wait for.</param>
    /// <returns>Whether the condition held before the deadline.</returns>
    private static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < Deadline)
        {
            if (condition()) return true;
            await Task.Delay(30);
        }

        return condition();
    }

    /// <summary>Reads an element's bounds in window coordinates.</summary>
    /// <param name="element">A realized element or open menu presenter.</param>
    /// <returns>The bounds in device-independent pixels.</returns>
    private static Rect ElementBounds(FrameworkElement element) =>
        element.TransformToVisual(null).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

    /// <summary>Converts a point in an element to window coordinates.</summary>
    /// <param name="element">A realized element.</param>
    /// <param name="local">The point in the element's coordinates.</param>
    /// <returns>The point in device-independent pixels.</returns>
    private static Point RootPoint(FrameworkElement element, Point local) =>
        element.TransformToVisual(null).TransformPoint(local);

    /// <summary>Reports whether a menu lies beside a target, within the menu's shadow and placement margin.</summary>
    /// <param name="menu">The open menu's bounds, or empty bounds when none opened.</param>
    /// <param name="target">The focused container's bounds.</param>
    /// <returns>True when the slack-grown menu touches the target.</returns>
    private static bool Touches(Rect menu, Rect target) =>
        menu.Width > 0 && target.Width > 0 &&
        menu.X - MenuSlack <= target.X + target.Width && target.X <= menu.X + menu.Width + MenuSlack &&
        menu.Y - MenuSlack <= target.Y + target.Height && target.Y <= menu.Y + menu.Height + MenuSlack;

    /// <summary>Reports whether a menu opened at a pointer position, within the menu's shadow and placement margin.</summary>
    /// <param name="menu">The open menu's bounds, or empty bounds when none opened.</param>
    /// <param name="point">The pointer position in window coordinates.</param>
    /// <returns>True when the slack-grown menu contains the point.</returns>
    private static bool Surrounds(Rect menu, Point point) =>
        menu.Width > 0 && point.X >= menu.X - MenuSlack && point.X <= menu.X + menu.Width + MenuSlack &&
        point.Y >= menu.Y - MenuSlack && point.Y <= menu.Y + menu.Height + MenuSlack;

    /// <summary>Counts one tile's thumbnail requests.</summary>
    /// <param name="tile">The tile.</param>
    /// <returns>Its request count.</returns>
    private int Requests(ThumbnailTile tile) => _requests.GetValueOrDefault(tile);

    /// <summary>Counts every thumbnail request since the last reset.</summary>
    /// <returns>The total.</returns>
    private int TotalRequests() => _requests.Values.Sum();

    /// <summary>Counts the current source's realized tiles.</summary>
    /// <returns>The realized count.</returns>
    private int RealizedCount() => _current.Count(tile => tile.IsRealized);

    /// <summary>Summarizes request and realization counts for a receipt line.</summary>
    /// <returns>The summary.</returns>
    private string Describe()
    {
        var panel = PanelTiles().Count;
        return string.Create(CultureInfo.InvariantCulture,
            $"panel={panel}; realized={RealizedCount()}; requested={_requests.Count}; total={TotalRequests()}");
    }

    /// <summary>Counts each gallery request without loading artwork.</summary>
    /// <param name="sender">The gallery.</param>
    /// <param name="tile">The requested tile.</param>
    private void OnThumbnailRequested(object? sender, ThumbnailTile tile) => _requests[tile] = Requests(tile) + 1;

    /// <summary>Adds two new commands per gesture, as an application's copy commands would.</summary>
    /// <param name="sender">The gallery.</param>
    /// <param name="args">The validated gesture.</param>
    private void OnItemContextRequested(object? sender, ThumbnailContextRequestedEventArgs args)
    {
        _raised.Add(args);
        if (!_addCommands)
        {
            _commands = [];
            return;
        }

        var name = new MenuFlyoutItem { Text = "Probe copy name" };
        var path = new MenuFlyoutItem { Text = "Probe copy path" };
        args.Items.Add(name);
        args.Items.Add(path);
        _commands = [name, path];
    }

    /// <summary>Records whether each gesture reached the item view and whether the gallery handled it.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The gesture after the gallery's handler ran.</param>
    private void OnObservedContextRequested(UIElement sender, ContextRequestedEventArgs args) =>
        _observed.Add(args.Handled);

    /// <summary>Fills a List row's two cells and marks it as a table row, as an application template would bind them.</summary>
    /// <param name="sender">The item view.</param>
    /// <param name="args">The container's binding notification.</param>
    /// <remarks>Registers no phase callback, so the gallery's own phased thumbnail requests are untouched.</remarks>
    private void OnRowContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || args.Phase != 0 || args.Item is not GalleryContextProbeTile tile ||
            args.ItemContainer.ContentTemplateRoot is not Grid { Children.Count: 2 } row ||
            row.Children[0] is not TextBlock name || row.Children[1] is not TextBlock kind) return;
        FileTableBehavior.SetIsRow(row, true);
        name.Text = tile.DisplayName;
        kind.Text = tile.Kind;
    }

    /// <summary>Creates the two sortable header columns whose widths the table copies into each row.</summary>
    private void BuildHeader()
    {
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        _header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (var button in new[] { _nameHeader, _kindHeader })
        {
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            _header.Children.Add(button);
        }

        Grid.SetColumn(_kindHeader, 1);
        FileTableBehavior.SetSortProperty(_nameHeader, nameof(ThumbnailTile.DisplayName));
        FileTableBehavior.SetSortProperty(_kindHeader, nameof(GalleryContextProbeTile.Kind));
    }

    /// <summary>Creates a two-cell row template; the cells are filled when each container binds.</summary>
    /// <returns>The row template.</returns>
    private static DataTemplate CreateRowTemplate() => (DataTemplate)XamlReader.Load(
        """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <Grid Padding="8,6" MinHeight="36">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="220" />
                    <ColumnDefinition Width="*" />
                </Grid.ColumnDefinitions>
                <TextBlock VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
                <TextBlock Grid.Column="1" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
            </Grid>
        </DataTemplate>
        """);

    /// <summary>Creates distinct tiles whose kind text never equals a display name.</summary>
    /// <param name="prefix">Distinguishes a replacement source from the original.</param>
    /// <returns>New tiles.</returns>
    private static List<GalleryContextProbeTile> CreateTiles(string prefix) =>
        Enumerable.Range(0, TileCount).Select(index => new GalleryContextProbeTile
        {
            DisplayName = string.Create(CultureInfo.InvariantCulture, $"{prefix} {index:D3}"),
            Kind = string.Create(CultureInfo.InvariantCulture, $"Kind {index % 7}-{index:D3}")
        }).ToList();

    /// <summary>Records one observed invariant and continues, so later evidence is retained.</summary>
    /// <param name="name">Stable assertion name.</param>
    /// <param name="passed">The observed result.</param>
    /// <param name="detail">Optional observed counts or geometry.</param>
    /// <returns>The observed result, for cases that depend on it.</returns>
    private bool Check(string name, bool passed, string? detail = null)
    {
        _checks++;
        if (!passed) _failures++;
        Record(name, passed, detail);
        return passed;
    }

    /// <summary>Appends bounded evidence without replacing an earlier run.</summary>
    /// <param name="name">Assertion or terminal stage.</param>
    /// <param name="passed">Whether the observation passed.</param>
    /// <param name="detail">Optional failure, counts or geometry.</param>
    private void Record(string name, bool passed, string? detail = null) =>
        File.AppendAllText(_receipt, JsonSerializer.Serialize(new { name, passed, detail }) + Environment.NewLine);
}
