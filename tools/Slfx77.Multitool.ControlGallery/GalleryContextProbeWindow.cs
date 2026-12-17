// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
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
    private readonly List<(bool Handled, bool HasPosition)> _observed = [];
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
            await RunTableLayoutCasesAsync();
            await RunPublicationScrollCasesAsync();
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
        _gallery.ItemsView.RemoveHandler(UIElement.ContextRequestedEvent, _observer);
        FileTableBehavior.SetIsEnabled(_tableHost, false);
        _gallery.Dispose();
        _root.Children.Clear();
        return ValueTask.CompletedTask;
    }

    /// <summary>Checks that List mode requests nothing by default, and requests, releases and re-realizes on demand.</summary>
    /// <returns>Completion after the list and thumbnail checks.</returns>
    private async Task RunListRequestCasesAsync()
    {
        _nameHeader.Focus(FocusState.Programmatic);
        await WaitUntilAsync(() => PanelTiles().Count > 0);
        await SettleAsync();
        var rowTransitions = _gallery.ItemsView.ItemContainerTransitions;
        Check("list-enters-with-stationary-dividers",
            !rowTransitions.Any(t => t is EntranceThemeTransition) &&
            rowTransitions.Any(t => t is AddDeleteThemeTransition) &&
            rowTransitions.Any(t => t is ReorderThemeTransition) &&
            rowTransitions.Any(t => t is ContentThemeTransition));
        Check("list-flag-default-off", !_gallery.RequestsThumbnailsInList);
        Check("list-flag-off-requests-nothing", _requests.Count == 0 && PanelTiles().Count > 0 &&
                                                _current.TrueForAll(tile => !tile.IsRealized), Describe());

        _gallery.RequestsThumbnailsInList = true;
        await SettleAsync();
        var before = PanelTiles();
        Check("list-toggle-on-requests-each-realized-row-once", RequestedOncePerRealized(before), Describe());

        await ScrollToAsync(true);
        var after = PanelTiles();
        var nativeRetained = before.Except<ThumbnailTile>(after, ReferenceEqualityComparer.Instance)
            .Where(IsCurrentNativeContainerRetained).ToList();
        var departed = before.Except<ThumbnailTile>(after, ReferenceEqualityComparer.Instance)
            .Where(tile => !nativeRetained.Contains(tile, ReferenceEqualityComparer.Instance)).ToList();
        var arrived = after.Except<ThumbnailTile>(before, ReferenceEqualityComparer.Instance).ToList();
        Check("list-recycle-releases-departed-rows",
            departed.Count > 0 && departed.TrueForAll(tile => !tile.IsRealized) &&
            nativeRetained.TrueForAll(tile => tile.IsRealized) && RealizedCount() < TileCount / 2,
            string.Create(CultureInfo.InvariantCulture,
                $"departed={departed.Count}; nativeRetained={nativeRetained.Count}; {Describe()}; retainedOutsidePanel={JsonSerializer.Serialize(_current.Where(tile => tile.IsRealized && !after.Contains(tile)).Select(NativeTileObservation))}"));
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
        Check("thumbnails-use-theme-transitions",
            _gallery.ItemsView.ReadLocalValue(ItemsControl.ItemContainerTransitionsProperty) == DependencyProperty.UnsetValue);
        Check("thumbnails-request-each-realized-tile-once", RequestedOncePerRealized(PanelTiles()), Describe());
        total = TotalRequests();
        _gallery.ViewMode = BrowserViewMode.List;
        Check("list-restores-stationary-dividers", ReferenceEquals(rowTransitions, _gallery.ItemsView.ItemContainerTransitions));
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

    /// <summary>Checks real horizontal table reachability and retained mode state before restoring the context fixture.</summary>
    /// <returns>Completion after the native layout checks and restoration of the original schema and source.</returns>
    private async Task RunTableLayoutCasesAsync()
    {
        var originalWidths = HeaderWidths();
        var originalMinimums = _header.ColumnDefinitions.Select(column => column.MinWidth).ToArray();
        var originalHostWidth = _tableHost.Width;
        var originalSource = _current;
        var originalSelection = _gallery.ItemsView.SelectedItem;
        var originalRequests = _gallery.RequestsThumbnailsInList;
        try
        {
            _gallery.RequestsThumbnailsInList = false;
            _gallery.ViewMode = BrowserViewMode.List;
            _tableHost.Width = 276;
            _header.ColumnDefinitions[0].Width = new GridLength(460);
            _header.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            _header.ColumnDefinitions[1].MinWidth = 180;
            var userWidths = HeaderWidths();
            _gallery.ResetScrollPositions();
            await SettleAsync();
            var scroll = TableScrollViewer();
            if (!Check("table-list-has-horizontal-overflow",
                    await WaitUntilAsync(() => scroll.ScrollableWidth > scroll.ViewportWidth), DescribeLayout(scroll)))
            {
                return;
            }

            await SetTableOffsetsAsync(0, 0);
            await CheckTableAlignmentAsync("origin");
            var finalSplitter = _header.Children.OfType<CommunityToolkit.WinUI.Controls.GridSplitter>().Last();
            finalSplitter.StartBringIntoView();
            Check("table-final-splitter-bring-into-view",
                await WaitUntilAsync(() => scroll.HorizontalOffset > 1 &&
                    FitsHorizontally(ElementBounds(finalSplitter), ElementBounds(_gallery))),
                DescribeLayout(scroll));
            CheckHeaderHitTest("final-splitter", finalSplitter);
            await SetTableOffsetsAsync(0, 0);
            var state = State();
            await SetTableOffsetsAsync(0, Math.Min(900, scroll.ScrollableHeight / 3), followHorizontalEnd: true);
            var listX = scroll.HorizontalOffset;
            var listY = scroll.VerticalOffset;
            Check("table-list-scrolls-both-axes", listX > 0 && listY > 0, DescribeLayout(scroll));
            await CheckTableAlignmentAsync("scrolled");
            var row = await WaitForTableRowLayoutAsync();
            var viewport = ElementBounds(_gallery);
            var headerCell = ElementBounds(_kindHeader);
            var rowCell = ElementBounds((FrameworkElement)row.Children[1]);
            Check("table-final-header-and-cell-reachable",
                FitsHorizontally(headerCell, viewport) && FitsHorizontally(rowCell, viewport),
                string.Create(CultureInfo.InvariantCulture,
                    $"header={headerCell}; cell={rowCell}; viewport={viewport}; {DescribeLayout(scroll)}"));
            Check("table-scroll-preserves-selection-and-checks", State() == state);
            Check("table-list-retains-finite-vertical-viewport",
                _gallery.ItemsView.ItemsPanelRoot is ItemsStackPanel &&
                double.IsFinite(scroll.ViewportHeight) && scroll.ViewportHeight > 0 &&
                scroll.ViewportHeight < scroll.ExtentHeight && scroll.ActualHeight <= _root.ActualHeight + 1,
                DescribeLayout(scroll));
            var before = PanelTiles();
            await ScrollToAsync(true);
            var after = PanelTiles();
            Check("table-overflow-retains-bounded-vertical-realization",
                before.Count > 0 && before.Count < TileCount / 2 && after.Count > 0 && after.Count < TileCount / 2 &&
                before.Except<ThumbnailTile>(after, ReferenceEqualityComparer.Instance).Any(),
                string.Create(CultureInfo.InvariantCulture, $"before={before.Count}; after={after.Count}; {Describe()}"));
            await SetTableOffsetsAsync(listX, listY);

            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            await SettleAsync();
            scroll = TableScrollViewer();
            Check("table-thumbnail-mode-disables-horizontal-scrolling",
                _gallery.ItemsView.ItemsPanelRoot is ItemsWrapGrid &&
                scroll.HorizontalScrollMode == ScrollMode.Disabled &&
                scroll.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled &&
                scroll.ScrollableWidth <= 1 && Math.Abs(scroll.HorizontalOffset) <= 1,
                DescribeLayout(scroll));
            await SetTableOffsetsAsync(0, Math.Min(300, scroll.ScrollableHeight / 2));
            var thumbnailY = scroll.VerticalOffset;
            Check("table-modes-have-distinct-vertical-positions", thumbnailY > 0 && Math.Abs(thumbnailY - listY) > 1,
                string.Create(CultureInfo.InvariantCulture, $"listY={listY}; thumbnailY={thumbnailY}"));
            _gallery.ViewMode = BrowserViewMode.List;
            await CheckRestoredOffsetsAsync("table-list-restores-both-axes", listX, listY);
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            await CheckRestoredOffsetsAsync("table-thumbnails-restore-independent-vertical-offset", 0, thumbnailY);
            _gallery.ViewMode = BrowserViewMode.List;
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            _gallery.ViewMode = BrowserViewMode.List;
            await CheckRestoredOffsetsAsync("table-rapid-mode-switch-retains-pending-list-offsets", listX, listY);
            Check("table-mode-switches-retain-user-widths-and-units", HeaderWidths().SequenceEqual(userWidths));
            await CheckTableAlignmentAsync("restored");

            _root.Children.Remove(_tableHost);
            await SettleAsync();
            _root.Children.Add(_tableHost);
            await CheckRestoredOffsetsAsync("table-remount-restores-both-axes", listX, listY);
            Check("table-remount-retains-user-widths-and-units", HeaderWidths().SequenceEqual(userWidths));
            await CheckTableAlignmentAsync("remounted");

            // Resize while a remembered List request is still pending: its old viewport must not block clamping.
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            _gallery.ViewMode = BrowserViewMode.List;
            _tableHost.Width = 420;
            await SettleAsync();
            scroll = TableScrollViewer();
            Check("table-resize-clamps-pending-mode-offsets",
                Math.Abs(scroll.HorizontalOffset - Math.Min(listX, scroll.ScrollableWidth)) <= 1 &&
                Math.Abs(scroll.VerticalOffset - Math.Min(listY, scroll.ScrollableHeight)) <= 1,
                DescribeLayout(scroll));
            Check("table-resize-retains-user-widths-and-units", HeaderWidths().SequenceEqual(userWidths));
            Check("table-resize-clamps-horizontal-offset",
                scroll.HorizontalOffset >= 0 && scroll.HorizontalOffset <= scroll.ScrollableWidth + 1,
                DescribeLayout(scroll));
            await SetTableOffsetsAsync(0, listY, followHorizontalEnd: true);
            await CheckTableAlignmentAsync("resized");
            _tableHost.Width = 276;
            await SettleAsync();

            // A reset owns zero in both modes even if a nonzero mode return was queued immediately before it.
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            _gallery.ViewMode = BrowserViewMode.List;
            _gallery.ResetScrollPositions();
            await CheckRestoredOffsetsAsync("table-explicit-reset-overrides-pending-mode-return", 0, 0);
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            await CheckRestoredOffsetsAsync("table-pending-mode-reset-clears-other-mode", 0, 0);
            _gallery.ViewMode = BrowserViewMode.List;
            await SetTableOffsetsAsync(listX, listY);

            // Replace while a List restoration is still queued, so an obsolete request cannot restore either axis.
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            _gallery.ViewMode = BrowserViewMode.List;
            _current = CreateTiles("Layout replacement");
            FileTableBehavior.SetSource(_tableHost, _current);
            await CheckRestoredOffsetsAsync("table-source-replacement-clears-pending-list-offsets", 0, 0);
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            await CheckRestoredOffsetsAsync("table-source-replacement-clears-thumbnail-offset", 0, 0);
            Check("table-source-replacement-retains-user-widths-and-units", HeaderWidths().SequenceEqual(userWidths));
        }
        catch (Exception error)
        {
            Check("table-layout-cases-completed", false, error.ToString());
        }
        finally
        {
            _gallery.RequestsThumbnailsInList = originalRequests;
            _gallery.ViewMode = BrowserViewMode.List;
            for (var index = 0; index < originalWidths.Length; index++)
            {
                _header.ColumnDefinitions[index].Width = originalWidths[index];
                _header.ColumnDefinitions[index].MinWidth = originalMinimums[index];
            }
            _tableHost.Width = originalHostWidth;
            _current = originalSource;
            FileTableBehavior.SetSource(_tableHost, _current);
            _gallery.ItemsView.SelectedItem = originalSelection;
            _gallery.ResetScrollPositions();
            _nameHeader.Focus(FocusState.Programmatic);
            await SettleAsync();
        }
    }

    /// <summary>Observes immutable recipe replacement through the production projection and native selection path.</summary>
    /// <returns>Completion after exact-offset, independent-mode and stale-restoration checks.</returns>
    private async Task RunPublicationScrollCasesAsync()
    {
        var originalSource = _gallery.ItemsView.ItemsSource;
        var originalSelection = _gallery.ItemsView.SelectedItem;
        var originalMode = _gallery.ViewMode;
        var rows = CreateTiles("Recipe");
        using var filter = new BrowserFilterController<GalleryContextProbeTile>(tile => new[] { tile.DisplayName });
        filter.ReplaceItems(rows);
        try
        {
            _gallery.ItemsView.ItemsSource = filter.VisibleItems;
            _gallery.ViewMode = BrowserViewMode.List;
            await ScrollToAsync(true);
            var index = Math.Min(TileCount - 1, ((ItemsStackPanel)_gallery.ItemsView.ItemsPanelRoot).FirstVisibleIndex + 1);
            _gallery.ItemsView.SelectedItem = rows[index];
            await ScrollToAsync(true);
            var scroll = TableScrollViewer();
            var listX = scroll.HorizontalOffset;
            var listY = scroll.VerticalOffset;
            GalleryContextProbeTile replacement = rows[index];
            Action replace = () => replacement = ReplaceProbeTile(filter, rows, index);
            _gallery.PublishPreservingView(replace);
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-list-replacement-retains-native-offsets", listX, listY);
            Check("recipe-list-replacement-rebinds-selection", ReferenceEquals(_gallery.ItemsView.SelectedItem, replacement));

            // The bottom witness above is intentional. Mode switches can refine virtual extent estimates,
            // so give the independent mode/failure witnesses a reachable midrange baseline first.
            await SetTableOffsetsAsync(listX, Math.Min(900, scroll.ScrollableHeight / 3));
            listX = scroll.HorizontalOffset;
            listY = scroll.VerticalOffset;
            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            await SettleAsync();
            await SetTableOffsetsAsync(0, Math.Min(300, TableScrollViewer().ScrollableHeight / 2));
            var thumbnailY = TableScrollViewer().VerticalOffset;
            index = Math.Min(TileCount - 1, ((ItemsWrapGrid)_gallery.ItemsView.ItemsPanelRoot).FirstVisibleIndex + 1);
            _gallery.ItemsView.SelectedItem = rows[index];
            await SetTableOffsetsAsync(0, thumbnailY);
            _gallery.PublishPreservingView(replace);
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-thumbnail-replacement-retains-native-offset", 0, thumbnailY);
            Check("recipe-thumbnail-replacement-rebinds-selection", ReferenceEquals(_gallery.ItemsView.SelectedItem, replacement));
            _gallery.ViewMode = BrowserViewMode.List;
            _gallery.PublishPreservingView(replace);
            await CheckRestoredOffsetsAsync("recipe-pending-list-return-survives-publication", listX, listY);
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-replacement-retains-other-mode-position", listX, listY);

            _gallery.ViewMode = BrowserViewMode.Thumbnails;
            _gallery.PublishPreservingView(replace);
            await CheckRestoredOffsetsAsync("recipe-pending-thumbnail-return-survives-publication", 0, thumbnailY);
            _gallery.ViewMode = BrowserViewMode.List;
            await SettleAsync();

            _gallery.PublishPreservingView(() => _gallery.ViewMode = BrowserViewMode.Thumbnails);
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-mode-change-rejects-old-position", 0, thumbnailY);
            _gallery.ViewMode = BrowserViewMode.List;
            await SettleAsync();

            var expected = new InvalidOperationException("Probe publication failed after committing a recipe.");
            Exception? observed = null;
            try
            {
                _gallery.PublishPreservingView(() =>
                {
                    replace();
                    throw expected;
                });
            }
            catch (InvalidOperationException error) { observed = error; }
            await SettleAsync();
            Check("recipe-publication-failure-preserves-original-exception-and-commit",
                ReferenceEquals(expected, observed) && ReferenceEquals(_gallery.ItemsView.SelectedItem, replacement));
            await CheckRestoredOffsetsAsync("recipe-publication-failure-retains-position", listX, listY);

            _gallery.PublishPreservingView(() => filter.SetFilter("No matching recipe"));
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-filter-reset-rejects-old-position", 0, 0);
            filter.SetFilter(string.Empty);
            await ScrollToAsync(true);
            _gallery.PublishPreservingView(_gallery.ResetScrollPositions);
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-explicit-reset-rejects-old-position", 0, 0);

            await ScrollToAsync(true);
            _gallery.PublishPreservingView(() => _gallery.ItemsView.ItemsSource = CreateTiles("New source"));
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-source-replacement-rejects-old-position", 0, 0);

            var appended = new ObservableCollection<GalleryContextProbeTile>(CreateTiles("Append"));
            _gallery.ItemsView.ItemsSource = appended;
            await ScrollToAsync(true);
            _gallery.ResetScrollPositions();
            appended.Add(new GalleryContextProbeTile { DisplayName = "Appended", Kind = "New" });
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-structural-add-retains-intentional-reset", 0, 0);

            // An immutable publication must not turn the earlier explicit reset into cancelable publication work.
            await ScrollToAsync(true);
            _gallery.ResetScrollPositions();
            _gallery.PublishPreservingView(() =>
            {
                var previous = appended[0];
                appended[0] = new GalleryContextProbeTile { DisplayName = previous.DisplayName, Kind = previous.Kind };
            });
            appended.Add(new GalleryContextProbeTile { DisplayName = "After publication", Kind = "New" });
            await SettleAsync();
            await CheckRestoredOffsetsAsync("recipe-publication-and-structural-add-retain-intentional-reset", 0, 0);
        }
        finally
        {
            _gallery.ViewMode = originalMode;
            _gallery.ItemsView.ItemsSource = originalSource;
            _gallery.ItemsView.SelectedItem = originalSelection;
            _gallery.ResetScrollPositions();
            await SettleAsync();
        }
    }

    /// <summary>Replaces one immutable wrapper and rebinds selection exactly as a recipe-refresh adapter does.</summary>
    /// <param name="filter">The production shared projection publishing indexed replacements.</param>
    /// <param name="rows">The retained source ordering.</param>
    /// <param name="index">The selected occurrence whose recipe changed.</param>
    /// <returns>The new selected wrapper; this helper never scrolls.</returns>
    private GalleryContextProbeTile ReplaceProbeTile(BrowserFilterController<GalleryContextProbeTile> filter,
        List<GalleryContextProbeTile> rows, int index)
    {
        var previous = rows[index];
        var replacement = new GalleryContextProbeTile { DisplayName = previous.DisplayName, Kind = previous.Kind };
        rows[index] = replacement;
        filter.ReplaceItems(rows);
        _gallery.ItemsView.SelectedItem = replacement;
        return replacement;
    }

    /// <summary>Captures retained authored widths, including star units, independently of measured layout.</summary>
    /// <returns>The current header column values.</returns>
    private GridLength[] HeaderWidths() => _header.ColumnDefinitions.Select(column => column.Width).ToArray();

    /// <summary>Finds the existing native item scroller without traversing item templates.</summary>
    /// <returns>The gallery's native scroll host.</returns>
    /// <exception cref="InvalidOperationException">The gallery has not mounted its scroll host.</exception>
    private ScrollViewer TableScrollViewer() => FindScrollViewer(_gallery.ItemsView) ??
        throw new InvalidOperationException("The gallery has no table scroll host.");

    /// <summary>Moves both native scroll axes and waits for their requested, extent-clamped positions.</summary>
    /// <param name="horizontal">The desired horizontal offset in DIPs.</param>
    /// <param name="vertical">The desired vertical offset in DIPs.</param>
    /// <param name="followHorizontalEnd">Recomputes the trailing edge after native realization changes the extent.</param>
    /// <returns>Completion after realization and offset movement settle.</returns>
    /// <exception cref="TimeoutException">The native scroll host did not reach the requested position.</exception>
    private async Task SetTableOffsetsAsync(double horizontal, double vertical, bool followHorizontalEnd = false)
    {
        var scroll = TableScrollViewer();
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < Deadline)
        {
            scroll.ChangeView(followHorizontalEnd ? scroll.ScrollableWidth : Math.Min(horizontal, scroll.ScrollableWidth),
                Math.Min(vertical, scroll.ScrollableHeight), null, true);
            await SettleAsync();
            var targetX = followHorizontalEnd ? scroll.ScrollableWidth : Math.Min(horizontal, scroll.ScrollableWidth);
            if (Math.Abs(scroll.HorizontalOffset - targetX) <= 1 &&
                Math.Abs(scroll.VerticalOffset - Math.Min(vertical, scroll.ScrollableHeight)) <= 1)
            {
                return;
            }
        }
        throw new TimeoutException("The table did not reach its requested offsets: " + DescribeLayout(scroll));
    }

    /// <summary>Observes restored offsets without issuing a scroll request that could mask a restoration defect.</summary>
    /// <param name="name">The stable receipt check name.</param>
    /// <param name="horizontal">The expected horizontal offset.</param>
    /// <param name="vertical">The expected independent mode offset.</param>
    /// <returns>Completion after the pending native restoration settles or times out.</returns>
    private async Task CheckRestoredOffsetsAsync(string name, double horizontal, double vertical)
    {
        await SettleAsync();
        var scroll = TableScrollViewer();
        var restored = await WaitUntilAsync(() => Math.Abs(scroll.HorizontalOffset - horizontal) <= 1 &&
                                                  Math.Abs(scroll.VerticalOffset - vertical) <= 1);
        Check(name, restored, DescribeLayout(scroll));
    }

    /// <summary>Compares actual cell edges after all header, container and row insets and horizontal offsets apply.</summary>
    /// <param name="stage">The scroll, mode, mount or resize transition being observed.</param>
    /// <returns>Completion after the current native visible row has stable positive layout.</returns>
    private async Task CheckTableAlignmentAsync(string stage)
    {
        var row = await WaitForTableRowLayoutAsync(stage);
        var headerX = _header.TransformToVisual(_root).TransformPoint(new Point(_header.Padding.Left, 0)).X;
        var rowX = row.TransformToVisual(_root).TransformPoint(new Point(row.Padding.Left, 0)).X;
        var aligned = Math.Abs(headerX - rowX) <= 1;
        for (var index = 0; index < _header.ColumnDefinitions.Count; index++)
        {
            var headerWidth = _header.ColumnDefinitions[index].ActualWidth;
            var rowWidth = row.ColumnDefinitions[index].ActualWidth;
            aligned &= headerWidth > 0 && rowWidth > 0 && Math.Abs(headerWidth - rowWidth) <= 1;
            headerX += headerWidth;
            rowX += rowWidth;
            aligned &= Math.Abs(headerX - rowX) <= 1;
        }
        Check("table-column-alignment-" + stage, aligned, DescribeTableGeometry(row));
        if (stage != "origin")
        {
            CheckHeaderHitTest("final-header-" + stage, _kindHeader);
        }
    }

    /// <summary>Checks native visible hit geometry, which transformed bounds alone cannot prove through layout clips.</summary>
    /// <param name="stage">The stable transition and header-part name for the receipt.</param>
    /// <param name="target">The trailing header button or splitter expected inside the viewport.</param>
    private void CheckHeaderHitTest(string stage, FrameworkElement target)
    {
        var bounds = ElementBounds(target);
        var point = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var hits = VisualTreeHelper.FindElementsInHostCoordinates(point, _root).ToArray();
        Check("table-visible-hit-" + stage,
            FitsHorizontally(bounds, ElementBounds(_gallery)) &&
            hits.Any(hit => ReferenceEquals(hit, target) || HasVisualAncestor(hit, target)),
            string.Create(CultureInfo.InvariantCulture,
                $"target={bounds}; point={point}; hits=[{string.Join(",", hits.Select(hit => hit.GetType().Name))}]"));
    }

    /// <summary>Finds a current native visible-index row without treating cached rows' stale transforms as visibility.</summary>
    /// <param name="row">The first connected schema row in the native panel's visible range, or null.</param>
    /// <returns>True when a loaded current container owns connected, positive and visible row geometry.</returns>
    private bool TryGetVisibleTableRow(out Grid? row)
    {
        row = null;
        var view = _gallery.ItemsView;
        if (!_root.IsLoaded || !_tableHost.IsLoaded || !_gallery.IsLoaded || !view.IsLoaded ||
            _root.XamlRoot is not { } root ||
            view.ItemsPanelRoot is not ItemsStackPanel { IsLoaded: true, FirstVisibleIndex: >= 0 } panel ||
            !HasVisualAncestor(panel, view) || !HasVisualAncestor(view, _gallery) ||
            !HasVisualAncestor(_gallery, _tableHost) || !HasVisualAncestor(_tableHost, _root))
        {
            return false;
        }
        for (var index = panel.FirstVisibleIndex; index <= panel.LastVisibleIndex && index < view.Items.Count; index++)
        {
            // The remount receipt shows template IsLoaded can stay false while its native owner is loaded.
            // Validate the current owner, full visual ancestry and actual visible bounds, not that stale flag.
            if (view.ContainerFromIndex(index) is not GridViewItem
                { IsLoaded: true, ContentTemplateRoot: Grid candidate } container ||
                view.IndexFromContainer(container) != index ||
                !ReferenceEquals(view.ItemFromContainer(container), view.Items[index]) ||
                !ReferenceEquals(container.XamlRoot, root) || !ReferenceEquals(candidate.XamlRoot, root) ||
                !HasVisualAncestor(candidate, container) || !HasVisualAncestor(container, panel) ||
                candidate.ActualWidth <= 0 || candidate.ActualHeight <= 0 || candidate.Visibility != Visibility.Visible)
            {
                continue;
            }
            var bounds = candidate.TransformToVisual(view)
                .TransformBounds(new Rect(0, 0, candidate.ActualWidth, candidate.ActualHeight));
            if (bounds.Right <= 0 || bounds.Left >= view.ActualWidth ||
                bounds.Bottom <= 0 || bounds.Top >= view.ActualHeight)
            {
                continue;
            }
            row = candidate;
            return true;
        }
        return false;
    }

    /// <summary>Requires actual visual ownership rather than a retained XamlRoot or stale layout size alone.</summary>
    /// <param name="element">The template or native owner whose parent chain is examined.</param>
    /// <param name="ancestor">The exact expected owner in that chain.</param>
    /// <returns>True only when the current visual ancestry reaches the expected owner.</returns>
    private static bool HasVisualAncestor(DependencyObject element, DependencyObject ancestor)
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (ReferenceEquals(parent, ancestor))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Waits for stable positive layout of the selected native visible row without requiring correct alignment.</summary>
    /// <param name="stage">The transition whose row lookup and layout are being observed.</param>
    /// <returns>The same visible row observed with unchanged geometry over four native settling samples.</returns>
    /// <exception cref="TimeoutException">The visible row or its cells never receive stable positive layout.</exception>
    private async Task<Grid> WaitForTableRowLayoutAsync(string stage = "cell-reachability")
    {
        Grid? previousRow = null;
        var previous = string.Empty;
        var stable = 0;
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < Deadline)
        {
            await Task.Delay(40);
            if (!TryGetVisibleTableRow(out var row) || row is null)
            {
                stable = 0;
                continue;
            }
            var current = DescribeTableGeometry(row);
            var ready = FileTableBehavior.GetIsRow(row) && row.ActualWidth > 0 && row.ActualHeight > 0 &&
                        row.ColumnDefinitions.Count == _header.ColumnDefinitions.Count &&
                        row.ColumnDefinitions.All(column => column.ActualWidth > 0) &&
                        row.Children.Count == 2 && row.Children.OfType<FrameworkElement>()
                            .All(cell => cell.ActualWidth > 0 && cell.ActualHeight > 0);
            stable = ready && ReferenceEquals(previousRow, row) && current == previous ? stable + 1 : 0;
            previousRow = row;
            previous = current;
            if (stable >= 4)
            {
                return row;
            }
        }
        throw new TimeoutException($"The native visible table row did not receive stable positive cell layout ({stage}): " +
                                   previous + "; lookup=" + DescribeTableRowLookup());
    }

    /// <summary>Captures the exact native lookup predicates and mounted geometry when no visible row becomes ready.</summary>
    /// <returns>Bounded visible/cache ranges, bidirectional container identities and connected visual bounds.</returns>
    private string DescribeTableRowLookup()
    {
        var view = _gallery.ItemsView;
        var panel = view.ItemsPanelRoot as ItemsStackPanel;
        var first = panel?.FirstVisibleIndex ?? -1;
        var last = panel?.LastVisibleIndex ?? -1;
        var visibleIndices = Enumerable.Range(Math.Max(0, first),
            Math.Min(8, Math.Max(0, Math.Min(last + 1, view.Items.Count) - Math.Max(0, first))));
        return JsonSerializer.Serialize(new
        {
            mode = _gallery.ViewMode.ToString(),
            items = view.Items.Count,
            firstVisible = first,
            lastVisible = last,
            firstCache = panel?.FirstCacheIndex,
            lastCache = panel?.LastCacheIndex,
            panelChildren = panel?.Children.Count,
            root = DescribeTableElement(_root),
            host = DescribeTableElement(_tableHost),
            gallery = DescribeTableElement(_gallery),
            itemView = DescribeTableElement(view),
            scroll = DescribeTableElement(FindScrollViewer(view)),
            itemsPanel = DescribeTableElement(view.ItemsPanelRoot),
            visible = visibleIndices.Select(index => DescribeTableContainer(index,
                view.ContainerFromIndex(index) as GridViewItem)).ToArray(),
            nativeChildren = panel?.Children.OfType<GridViewItem>().Take(8)
                .Select(container => DescribeTableContainer(view.IndexFromContainer(container), container)).ToArray()
        });
    }

    /// <summary>Records every container and template predicate used by the visible-row lookup.</summary>
    /// <param name="index">The reported native item index, which may be invalid for a stale container.</param>
    /// <param name="container">The native indexed or panel-owned container, if one exists.</param>
    /// <returns>Item identities, row schema and actual connected container/template geometry.</returns>
    private object DescribeTableContainer(int index, GridViewItem? container)
    {
        var view = _gallery.ItemsView;
        var expected = index >= 0 && index < view.Items.Count ? view.Items[index] : null;
        var item = container is null ? null : view.ItemFromContainer(container);
        var row = container?.ContentTemplateRoot as Grid;
        return new
        {
            index,
            expected = (expected as ThumbnailTile)?.DisplayName,
            item = (item as ThumbnailTile)?.DisplayName,
            sameItem = expected is not null && ReferenceEquals(expected, item),
            reverseIndex = container is null ? -1 : view.IndexFromContainer(container),
            sameIndexedContainer = index >= 0 && index < view.Items.Count &&
                                   ReferenceEquals(container, view.ContainerFromIndex(index)),
            container = DescribeTableElement(container),
            templateRoot = DescribeTableElement(container?.ContentTemplateRoot as FrameworkElement),
            isRow = row is not null && FileTableBehavior.GetIsRow(row),
            columns = row?.ColumnDefinitions.Select(column => column.ActualWidth).ToArray(),
            cellText = row?.Children.OfType<TextBlock>().Select(cell => cell.Text).ToArray()
        };
    }

    /// <summary>Separates loaded flags and cached sizes from actual ancestry in the mounted window.</summary>
    /// <param name="element">A fixture or native template element, or null when lookup failed.</param>
    /// <returns>Type, mounted ancestry, root identity, sizes and bounds only when the element is connected.</returns>
    private object? DescribeTableElement(FrameworkElement? element)
    {
        if (element is null)
        {
            return null;
        }
        var ancestry = new List<string>();
        var connected = false;
        for (DependencyObject? node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            ancestry.Add(node.GetType().Name);
            connected |= ReferenceEquals(node, _root);
        }
        return new
        {
            type = element.GetType().Name,
            element.IsLoaded,
            connected,
            sameXamlRoot = ReferenceEquals(element.XamlRoot, _root.XamlRoot),
            element.ActualWidth,
            element.ActualHeight,
            visibility = element.Visibility.ToString(),
            bounds = connected ? ElementBounds(element).ToString(CultureInfo.InvariantCulture) : null,
            ancestry
        };
    }

    /// <summary>Records individual native column and cell geometry without equating matching total widths with alignment.</summary>
    /// <param name="row">The current native visible schema row.</param>
    /// <returns>Invariant starting edges, column widths, cell bounds and native scroll geometry.</returns>
    private string DescribeTableGeometry(Grid row)
    {
        var headerStart = _header.TransformToVisual(_root).TransformPoint(new Point(_header.Padding.Left, 0)).X;
        var rowStart = row.TransformToVisual(_root).TransformPoint(new Point(row.Padding.Left, 0)).X;
        var headerWidths = string.Join(",", _header.ColumnDefinitions.Select(column =>
            column.ActualWidth.ToString(CultureInfo.InvariantCulture)));
        var rowWidths = string.Join(",", row.ColumnDefinitions.Select(column =>
            column.ActualWidth.ToString(CultureInfo.InvariantCulture)));
        var cells = string.Join(";", row.Children.OfType<FrameworkElement>().Select(ElementBounds));
        return string.Create(CultureInfo.InvariantCulture,
            $"headerStart={headerStart}; rowStart={rowStart}; headerWidths=[{headerWidths}]; rowWidths=[{rowWidths}]; cells=[{cells}]; {DescribeLayout(TableScrollViewer())}");
    }

    /// <summary>Requires a nonempty cell's horizontal bounds to lie within the visible gallery.</summary>
    /// <param name="cell">The transformed header or row cell bounds.</param>
    /// <param name="viewport">The gallery's visible bounds.</param>
    /// <returns>True when both horizontal edges are reachable within one DIP of layout rounding.</returns>
    private static bool FitsHorizontally(Rect cell, Rect viewport) => cell.Width > 0 &&
        cell.X >= viewport.X - 1 && cell.X + cell.Width <= viewport.X + viewport.Width + 1;

    /// <summary>Captures native scroll geometry for a bounded layout receipt.</summary>
    /// <param name="scroll">The gallery's current native scroll host.</param>
    /// <returns>Invariant offsets, extents and viewport dimensions.</returns>
    private static string DescribeLayout(ScrollViewer scroll) => string.Create(CultureInfo.InvariantCulture,
        $"x={scroll.HorizontalOffset}; y={scroll.VerticalOffset}; scrollableWidth={scroll.ScrollableWidth}; scrollableHeight={scroll.ScrollableHeight}; viewport={scroll.ViewportWidth}x{scroll.ViewportHeight}; extent={scroll.ExtentWidth}x{scroll.ExtentHeight}");

    /// <summary>Checks the composed menu, its admission rules and unchanged state through automation-peer gestures.</summary>
    /// <returns>Completion after eighteen checks, or one when the platform raises no automation gesture.</returns>
    private async Task RunAutomationContextCasesAsync()
    {
        await ScrollToAsync(false);
        _gallery.ItemsView.SelectedItem = _current[0];
        var target = await ContainerAsync(_current[2]);
        var state = State();
        var gesture = await GestureAsync(() => ShowContextMenuAsync(target), true);
        if (!Check("automation-gesture-reaches-item-view", gesture.Reached,
                "AutomationPeer.ShowContextMenu raised no ContextRequested; the automation cases cannot run.")) return;
        Check("automation-no-subscriber-retains-table-copy",
            gesture.MenusBefore == 0 && gesture.Raised == 0 && gesture.Handled && gesture.Keyboard &&
            gesture.Menus == 1 && gesture.Items.Count == 1 && IsKeyboardCopy(gesture.Items[0], _current[2]) && State() == state,
            JsonSerializer.Serialize(new
            {
                gesture.MenusBefore, gesture.Menus, gesture.Handled, gesture.Raised, gesture.Reached,
                items = gesture.Items.Select(item => new
                {
                    type = item.GetType().Name, text = (item as MenuFlyoutItem)?.Text, help = AutomationText(item)
                })
            }));

        _gallery.ItemContextRequested += OnItemContextRequested;
        await CheckAutomationMenuAsync("list", BrowserViewMode.List, true);
        _gallery.ViewMode = BrowserViewMode.Thumbnails;
        await SettleAsync();
        await CheckAutomationMenuAsync("thumbnails", BrowserViewMode.Thumbnails, false);
        _gallery.ViewMode = BrowserViewMode.List;
        await SettleAsync();

        _addCommands = false;
        target = await ContainerAsync(_current[2]);
        gesture = await GestureAsync(() => ShowContextMenuAsync(target), true);
        Check("empty-commands-retain-keyboard-table-copy", gesture.Raised == 1 && gesture.Menus == 1 && gesture.Handled &&
            gesture.Keyboard && gesture.Items.Count == 1 && IsKeyboardCopy(gesture.Items[0], _current[2]));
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
        Check(prefix + "-automation-menu-composition", gesture.Keyboard &&
            (mode == BrowserViewMode.List ? IsKeyboardMerged(gesture.Items, tile) : IsCommands(gesture.Items)),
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
                gesture.Keyboard && ReferenceEquals(_raised[^1].Tile, tile) && IsKeyboardMerged(gesture.Items, tile));
            Check("list-shift-f10-beside-container", Touches(gesture.Bounds, ElementBounds(container)),
                string.Create(CultureInfo.InvariantCulture, $"menu={gesture.Bounds}; container={ElementBounds(container)}"));
            gesture = await GestureAsync(() => PressKeyAsync(container, GalleryContextProbeInput.MenuKey, false), true);
            Check("list-menu-key-focused-container", gesture.Raised == 1 && gesture.Menus == 1 &&
                gesture.Keyboard && ReferenceEquals(_raised[^1].Tile, tile) && IsKeyboardMerged(gesture.Items, tile));
        }
        finally
        {
            if (restore) GalleryContextProbeInput.SetCursorPosition(cursor.X, cursor.Y);
        }
    }

    /// <summary>Checks that a disposed gallery ignores late subscribers and returns both keyboard and pointer menus to its table.</summary>
    /// <returns>Completion after one check, or two on the physical route.</returns>
    private async Task RunDisposalCasesAsync()
    {
        _gallery.Dispose();
        // Dispose retires the gallery-owned row template. The caller still owns this native table view.
        _gallery.ItemsView.ItemTemplate = CreateRowTemplate();
        await SettleAsync();
        var target = await ContainerAsync(_current[1]);
        // A late subscriber must not revive the retired gallery's menu.
        _gallery.ItemContextRequested += OnItemContextRequested;
        var state = State();
        var gesture = await GestureAsync(() => ShowContextMenuAsync(target), true);
        var row = target.ContentTemplateRoot as Grid;
        Check("disposed-gallery-returns-keyboard-table-copy",
            gesture.Raised == 0 && gesture.Menus == 1 && gesture.Handled && gesture.Keyboard &&
            gesture.Items.Count == 1 && IsKeyboardCopy(gesture.Items[0], _current[1]) && State() == state,
            string.Create(CultureInfo.InvariantCulture,
                $"reached={gesture.Reached}; menus={gesture.Menus}; containerLoaded={target.IsLoaded}; containerCurrent={IsCurrentNativeContainerRetained(_current[1])}; rowLoaded={row?.IsLoaded}; rowConnected={row is not null && HasVisualAncestor(row, target)}; rowRootCurrent={row?.XamlRoot is { } root && ReferenceEquals(root, target.XamlRoot)}; rowDataContextCurrent={row is not null && ReferenceEquals(row.DataContext, _current[1])}; headerConnected={HasVisualAncestor(_header, _root)}"));
        if (!_physicalInput || !OwnsForeground()) return;
        gesture = await GestureAsync(() => RightClickAsync(target), true);
        Check("disposed-gallery-returns-table-copy-only", gesture.Raised == 0 && gesture.Menus == 1 &&
            gesture.Items.Count == 1 && IsTableCopy(gesture.Items[0], string.Empty));
    }

    /// <summary>Performs one gesture and observes the raised arguments, open menus and the gesture's handled state.</summary>
    /// <param name="gesture">Raises the gesture; physical input is delivered asynchronously.</param>
    /// <param name="expectMenu">Whether to wait for a menu before the common settling interval.</param>
    /// <returns>The observation; every menu it found has been closed.</returns>
    private async Task<(int Raised, int Menus, List<MenuFlyoutItemBase> Items, Rect Bounds, bool Reached, bool Handled, int MenusBefore, bool Keyboard)>
        GestureAsync(Func<Task> gesture, bool expectMenu)
    {
        var menusBefore = OpenMenus().Count;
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
        var handled = _observed.Skip(observed).Any(value => value.Handled);
        var keyboard = reached && _observed.Skip(observed).All(value => !value.HasPosition);
        await CloseMenusAsync();
        return (_raised.Count - raised, menus.Count, items, bounds, reached, handled, menusBefore, keyboard);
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

    /// <summary>Requires application commands and one table-owned keyboard metadata submenu in the same native menu.</summary>
    /// <param name="items">The open menu's entries.</param>
    /// <param name="tile">The original gesture target, independent of preview selection.</param>
    /// <returns>Whether the exact commands precede the separator and correctly captured metadata.</returns>
    private bool IsKeyboardMerged(List<MenuFlyoutItemBase> items, GalleryContextProbeTile tile) =>
        items.Count == _commands.Length + 2 && IsCommands(items.GetRange(0, _commands.Length)) &&
        items[^2] is MenuFlyoutSeparator && IsKeyboardCopy(items[^1], tile);

    /// <summary>Checks the named metadata and exact payloads retained by this gallery's keyboard Copy submenu.</summary>
    /// <param name="item">The native table entry.</param>
    /// <param name="tile">The exact original gesture target.</param>
    /// <returns>Whether both metadata columns expose their captured original values.</returns>
    private static bool IsKeyboardCopy(MenuFlyoutItemBase item, GalleryContextProbeTile tile) =>
        TableLocalizationProbe.IsKeyboardCopy(item, CopyCaption, [(0, "Name", tile.DisplayName), (1, "Kind", tile.Kind)]);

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

    /// <summary>Reports whether an unexpected realized tile still has an actual current native container.</summary>
    /// <param name="tile">A tile marked realized outside the panel's current cache range.</param>
    /// <returns>Receipt data separating native retention from a gallery release failure.</returns>
    private object NativeTileObservation(ThumbnailTile tile)
    {
        var container = _gallery.ItemsView.ContainerFromItem(tile) as FrameworkElement;
        var nativeItem = container is null ? null : _gallery.ItemsView.ItemFromContainer(container) as ThumbnailTile;
        return new
        {
            name = tile.DisplayName, tile.IsRealized,
            containerPresent = container is not null, loaded = container?.IsLoaded,
            nativeItem = nativeItem?.DisplayName, sameNativeItem = ReferenceEquals(nativeItem, tile),
            currentNativeAssociation = IsCurrentNativeContainerRetained(tile),
            selected = ReferenceEquals(_gallery.ItemsView.SelectedItem, tile),
            focusOrSelectionPinned = PinnedTiles().Contains(tile)
        };
    }

    /// <summary>Recognizes framework-retained rows only through their loaded native identity, index and gallery ancestry.</summary>
    /// <param name="tile">A tile outside the panel's current cache range.</param>
    /// <returns>True when the exact current item still owns a loaded native container in this gallery.</returns>
    private bool IsCurrentNativeContainerRetained(ThumbnailTile tile)
    {
        if (_gallery.ItemsView.ContainerFromItem(tile) is not GridViewItem { IsLoaded: true } container ||
            !ReferenceEquals(_gallery.ItemsView.ItemFromContainer(container), tile))
        {
            return false;
        }
        var index = _gallery.ItemsView.IndexFromContainer(container);
        if (index < 0 || index >= _gallery.ItemsView.Items.Count ||
            !ReferenceEquals(_gallery.ItemsView.Items[index], tile) ||
            !ReferenceEquals(_gallery.ItemsView.ContainerFromIndex(index), container))
        {
            return false;
        }
        var belongsToView = false;
        for (DependencyObject? node = container; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, _gallery.ItemsView))
            {
                belongsToView = true;
            }
            if (ReferenceEquals(node, _gallery))
            {
                return belongsToView;
            }
        }
        return false;
    }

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

    /// <summary>Waits until native realization, scroll extents and current visible schema geometry stop changing.</summary>
    /// <returns>Completion after four stable observations or the deadline.</returns>
    /// <exception cref="TimeoutException">The native state remains unsettled throughout the bounded observation.</exception>
    private async Task SettleAsync()
    {
        var previous = string.Empty;
        var stable = 0;
        var elapsed = Stopwatch.StartNew();
        while (stable < 4 && elapsed.Elapsed < Deadline)
        {
            await Task.Delay(40);
            var tiles = PanelTiles();
            var layout = _gallery.ItemsView.IsLoaded && FindScrollViewer(_gallery.ItemsView) is { } scroll
                ? DescribeLayout(scroll)
                : "unmounted";
            if (_header.IsLoaded && TryGetVisibleTableRow(out var row) && row is not null)
            {
                layout += "; " + DescribeTableGeometry(row);
            }
            var current = string.Create(CultureInfo.InvariantCulture,
                $"{tiles.Count}:{(tiles.Count > 0 ? tiles[0].DisplayName : "")}:{TotalRequests()}:{RealizedCount()}:{layout}");
            stable = current == previous ? stable + 1 : 0;
            previous = current;
        }
        if (stable < 4)
        {
            throw new TimeoutException("The native gallery layout did not settle: " + previous);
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
        _observed.Add((args.Handled, args.TryGetPosition(sender, out _)));

    /// <summary>Creates the two sortable header columns whose widths the table copies into each row.</summary>
    private void BuildHeader()
    {
        // Match consumer header chrome so the probe also exercises nonzero padding and rounded background clipping.
        _header.Padding = new Thickness(8, 4, 8, 4);
        _header.Margin = new Thickness(0, 0, 0, 4);
        _header.CornerRadius = new CornerRadius(4);
        _header.Background = (Brush)Application.Current.Resources["SystemControlBackgroundListLowBrush"];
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

    /// <summary>Uses the compiled row resource so native template creation initializes bindings and the table schema marker.</summary>
    /// <returns>The same compiled two-cell template used across native realization and view-mode changes.</returns>
    /// <remarks>No probe phase callback competes with the production gallery's thumbnail callbacks.</remarks>
    private static DataTemplate CreateRowTemplate() =>
        (DataTemplate)Application.Current.Resources["GalleryContextProbeRowTemplate"];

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
