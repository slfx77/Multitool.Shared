using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises the shared gallery's real virtualization, recycling and source replacement with generated pixels.</summary>
internal sealed class ThumbnailGalleryPreview : IAsyncDisposable
{
    /// <summary>Every item whose reference is a multiple of this, and not a malformed item, is declined by its source.</summary>
    private const int DeclinedStride = 19;

    private readonly ThumbnailGallery _gallery = new();
    private readonly BrowserLocationBar _locationBar = new();
    private readonly BrowserFilterToolbar _toolbar = new();
    private readonly BrowserFilterController<GalleryThumbnailItem> _filter = new(
        static item => new[] { item.DisplayName, item.Metadata });
    private readonly CheckBox _validOnly = new();
    private readonly CheckBox _evenOnly = new();
    private IReadOnlyList<GalleryThumbnailItem> _items = [];
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly LocalizationController _localization;
    private ThumbnailLoader<int>? _loader;
    private IReadOnlyList<GalleryThumbnailItem> _previous = [];
    private CancellationTokenSource? _source;
    private int _generation;
    private int _upRequests;
    private bool _disposed;
    private Task? _disposeTask;

    /// <summary>Creates fixture actions around one retained shared control without copying its presentation.</summary>
    /// <param name="localization">The gallery window's display binding owner.</param>
    public ThumbnailGalleryPreview(LocalizationController localization)
    {
        _localization = localization;
        View = new Grid { Padding = new Thickness(24), RowSpacing = 12, Visibility = Visibility.Collapsed };
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        View.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var topRow = new Grid { ColumnSpacing = 12, MinWidth = 0 };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 0 });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(Action("Gallery.Thumbnails.Replace", OnReplace));
        actions.Children.Add(Action("Gallery.Thumbnails.Clear", OnClear));
        actions.Children.Add(Action("Gallery.Thumbnails.Inspect", OnInspect));
        var filters = new StackPanel { Spacing = 8 };
        ConfigureFilter(_validOnly, "Gallery.Thumbnails.ValidOnly");
        ConfigureFilter(_evenOnly, "Gallery.Thumbnails.EvenOnly");
        filters.Children.Add(_validOnly);
        filters.Children.Add(_evenOnly);
        _toolbar.Filters = filters;
        _toolbar.SearchChanged += OnSearchChanged;
        _ = _toolbar.InitializeAsync(_gallery, localization);
        topRow.Children.Add(_toolbar);
        Grid.SetColumn(actions, 1);
        topRow.Children.Add(actions);
        ConfigureLocation();
        View.Children.Add(_locationBar);
        Grid.SetRow(topRow, 1);
        View.Children.Add(topRow);
        Grid.SetRow(_gallery, 2);
        View.Children.Add(_gallery);
        Grid.SetRow(_state, 3);
        AutomationProperties.SetAutomationId(_state, "Gallery.Thumbnails.State");
        View.Children.Add(_state);
        _gallery.ItemsView.ItemsSource = _filter.VisibleItems;
        _gallery.ThumbnailRequested += OnThumbnailRequested;
        View.Loaded += OnLoaded;
    }

    /// <summary>The retained pane mounted in the development shell.</summary>
    public Grid View { get; }

    /// <summary>Creates a localized fixture action with a stable automation identity.</summary>
    /// <param name="key">The display key and automation identifier.</param>
    /// <param name="handler">The fixture action's routed callback.</param>
    /// <returns>A native button using the window's current theme.</returns>
    private Button Action(string key, RoutedEventHandler handler)
    {
        var button = new Button();
        _localization.Bind(button, ContentControl.ContentProperty, key);
        AutomationProperties.SetAutomationId(button, key);
        button.Click += handler;
        return button;
    }

    /// <summary>
    ///     Shows the shared location row one level below a fixture root, with its Include subfolders box, and counts
    ///     Up requests from the button and Alt+Up while focus is in this page.
    /// </summary>
    private void ConfigureLocation()
    {
        _locationBar.Initialize(_localization);
        // Synthetic source data, like the fixture's tile names: a folder one level below the root.
        _locationBar.Location = "Root/Folder";
        _locationBar.UpDestination = "Root";
        _locationBar.IncludeSubfoldersVisible = true;
        _locationBar.AcceleratorScope = View;
        _locationBar.UpRequested += OnUpRequested;
        _locationBar.IncludeSubfoldersChanged += OnIncludeSubfoldersChanged;
    }

    /// <summary>Counts one Up request and publishes it in the invariant state text.</summary>
    /// <param name="sender">The shared location row.</param>
    /// <param name="args">Unused.</param>
    private void OnUpRequested(object? sender, EventArgs args)
    {
        _upRequests++;
        Inspect();
    }

    /// <summary>Publishes the person's Include subfolders choice in the invariant state text.</summary>
    /// <param name="sender">The shared location row.</param>
    /// <param name="args">Unused.</param>
    private void OnIncludeSubfoldersChanged(object? sender, EventArgs args) => Inspect();

    /// <summary>Binds a detached fixture checkbox before its first opening and observes explicit changes.</summary>
    /// <param name="filter">The retained native checkbox.</param>
    /// <param name="key">The fixture's display key and stable automation identity.</param>
    private void ConfigureFilter(CheckBox filter, string key)
    {
        _localization.Bind(filter, ContentControl.ContentProperty, key);
        AutomationProperties.SetAutomationId(filter, key);
        filter.Checked += OnFilterChanged;
        filter.Unchecked += OnFilterChanged;
    }

    /// <summary>Projects the retained source through the shared query controller without reading or generating pixels.</summary>
    /// <param name="sender">The shared toolbar.</param>
    /// <param name="args">The query change notification.</param>
    private void OnSearchChanged(object? sender, EventArgs args) => ApplyFilter();

    /// <summary>Combines both explicit fixture checkboxes with the current shared search text.</summary>
    /// <param name="sender">The changed native checkbox.</param>
    /// <param name="args">The checked or unchecked notification.</param>
    private void OnFilterChanged(object sender, RoutedEventArgs args) => ApplyFilter();

    /// <summary>Captures checkbox values before a filtering transaction and refreshes invariant diagnostics.</summary>
    private void ApplyFilter()
    {
        if (_disposed) return;
        var validOnly = _validOnly.IsChecked == true;
        var evenOnly = _evenOnly.IsChecked == true;
        _filter.SetFilter(_toolbar.Query, item =>
            (!validOnly || item.Reference % 17 != 0) && (!evenOnly || item.Reference % 2 == 0));
        Inspect();
    }

    /// <summary>Initializes device-correct thumbnail loading once the real window scale is available.</summary>
    /// <param name="sender">The retained pane.</param>
    /// <param name="args">The native loaded event.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        View.Loaded -= OnLoaded;
        if (_disposed) return;
        var scale = View.XamlRoot?.RasterizationScale ?? 1;
        _loader = new ThumbnailLoader<int>(View.DispatcherQueue,
            (int)Math.Round(ThumbnailGallery.ThumbnailCellDips * scale), scale);
        ReplaceSource();
    }

    /// <summary>Adapts one realized tile to the existing shared typed loader.</summary>
    /// <param name="sender">The shared gallery.</param>
    /// <param name="tile">The source item whose bindings have completed.</param>
    private void OnThumbnailRequested(object? sender, ThumbnailTile tile)
    {
        if (tile is GalleryThumbnailItem item) _loader?.Request(item);
    }

    /// <summary>Replaces generated colors and identities while retaining the same native gallery.</summary>
    /// <param name="sender">The fixture action.</param>
    /// <param name="args">The native activation.</param>
    private void OnReplace(object sender, RoutedEventArgs args) => ReplaceSource();

    /// <summary>Retires the old worker before resetting items and beginning a new exact source generation.</summary>
    private void ReplaceSource()
    {
        if (_disposed || _loader is null) return;
        _source?.Cancel();
        _loader.ClearSession();
        _source?.Dispose();
        _source = new CancellationTokenSource();
        _previous = _items;
        var generation = ++_generation;
        _loader.BeginContentSession((reference, cellPixels, token) => Generate(reference, generation, cellPixels, token),
            _source.Token);
        var items = new GalleryThumbnailItem[512];
        for (var index = 0; index < 512; index++)
            items[index] = new GalleryThumbnailItem { Reference = index, DisplayName = $"tile-{index / 2:D3}" };
        _items = items;
        _filter.ReplaceItems(_items);
        Inspect();
    }

    /// <summary>
    ///     Builds deterministic straight-alpha pixels, with explicit malformed-image markers every seventeenth item and
    ///     a deliberate decline every nineteenth.
    /// </summary>
    /// <param name="reference">The exact generated source identity.</param>
    /// <param name="generation">The source revision that controls its color.</param>
    /// <param name="cellPixels">The requested device-pixel square.</param>
    /// <param name="cancellationToken">Cancellation from tile recycling, source replacement or disposal.</param>
    /// <returns>A fitted image, a declined result with its reason, or null for the fixture's malformed entries.</returns>
    private static ThumbnailContent? Generate(int reference, int generation, int cellPixels,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (reference % 17 == 0) return null;
        // Synthetic source data, like the fixture's paths; an application states its own localized reason.
        if (reference % DeclinedStride == 0)
            return ThumbnailContent.Declined(DocumentText.Raw(string.Create(CultureInfo.InvariantCulture,
                $"fixture/declined/item-{reference:D4}.rgba is not drawn: this source declines every nineteenth item.")));
        var height = Math.Max(1, cellPixels * 2 / 3);
        var rgba = new byte[checked(cellPixels * height * 4)];
        for (var offset = 0; offset < rgba.Length; offset += 4)
        {
            rgba[offset] = (byte)((reference * 31 + generation * 67) % 256);
            rgba[offset + 1] = (byte)((reference * 13 + generation * 37) % 256);
            rgba[offset + 2] = (byte)((reference * 7 + generation * 11) % 256);
            rgba[offset + 3] = 255;
        }
        return new ThumbnailContent(new DecodedImage(cellPixels, height, rgba));
    }

    /// <summary>Exercises a collection reset while the native gallery and source loader remain mounted.</summary>
    /// <param name="sender">The fixture action.</param>
    /// <param name="args">The native activation.</param>
    private void OnClear(object sender, RoutedEventArgs args)
    {
        _previous = _items;
        _items = [];
        _filter.ReplaceItems(_items);
        Inspect();
    }

    /// <summary>Captures current and retired item state without adding a separate rendering timer.</summary>
    /// <param name="sender">The fixture action.</param>
    /// <param name="args">The native activation.</param>
    private void OnInspect(object sender, RoutedEventArgs args) => Inspect();

    /// <summary>Publishes invariant fixture diagnostics for native acceptance checks.</summary>
    /// <remarks>
    ///     <c>declinedHelp</c> is true when at least one declined tile is realized and every realized one shows its
    ///     declined glyph and exposes its reason through its native container's automation peer, as assistive
    ///     technology reads it.
    /// </remarks>
    private void Inspect()
    {
        var selected = (_gallery.ItemsView.SelectedItem as GalleryThumbnailItem)?.Reference ?? -1;
        var declined = _items.Where(item => item.IsDeclined).ToArray();
        var declinedRealized = declined.Where(item => item.IsRealized).ToArray();
        var declinedHelp = declinedRealized.Length > 0 && declinedRealized.All(ExposesDeclineReason);
        _state.Text = string.Create(CultureInfo.InvariantCulture, $"generation={_generation};items={_items.Count};realized={_items.Count(item => item.IsRealized)};bitmaps={_items.Count(item => item.Thumbnail is not null)};previousRealized={_previous.Count(item => item.IsRealized)};previousBitmaps={_previous.Count(item => item.Thumbnail is not null)};selected={selected};mode={_gallery.ViewMode};visible={_filter.VisibleItems.Count};validOnly={_validOnly.IsChecked == true};evenOnly={_evenOnly.IsChecked == true};declined={declined.Length};declinedRealized={declinedRealized.Length};declinedHelp={declinedHelp};upRequests={_upRequests};includeSubfolders={_locationBar.IncludeSubfolders}");
    }

    /// <summary>Reads a declined tile's help text through its native container's automation peer and checks its glyph.</summary>
    /// <param name="item">A realized tile whose source declined artwork.</param>
    /// <returns>Whether the tile shows its declined glyph and its automation help text carries the decline reason.</returns>
    private bool ExposesDeclineReason(GalleryThumbnailItem item) =>
        item.PlaceholderGlyph == item.DeclinedGlyph &&
        _gallery.ItemsView.ContainerFromItem(item) is UIElement container &&
        FrameworkElementAutomationPeer.CreatePeerForElement(container)?.GetHelpText() is { } help &&
        help.Contains(item.DeclineReason, StringComparison.Ordinal);

    /// <summary>Retires generated work and awaits preference writes before releasing the shared view.</summary>
    /// <returns>The retained shutdown task, including any failure reported by an earlier call.</returns>
    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeCoreAsync());

    /// <summary>Detaches loading and filter callbacks and drains the toolbar before releasing realized bitmaps.</summary>
    private async Task DisposeCoreAsync()
    {
        _disposed = true;
        View.Loaded -= OnLoaded;
        _toolbar.SearchChanged -= OnSearchChanged;
        _locationBar.UpRequested -= OnUpRequested;
        _locationBar.IncludeSubfoldersChanged -= OnIncludeSubfoldersChanged;
        _validOnly.Checked -= OnFilterChanged;
        _validOnly.Unchecked -= OnFilterChanged;
        _evenOnly.Checked -= OnFilterChanged;
        _evenOnly.Unchecked -= OnFilterChanged;
        _gallery.ThumbnailRequested -= OnThumbnailRequested;
        _source?.Cancel();
        _loader?.Dispose();
        _source?.Dispose();
        try
        {
            await _toolbar.DisposeAsync();
        }
        finally
        {
            _gallery.Dispose();
            _filter.Dispose();
        }
    }
}
