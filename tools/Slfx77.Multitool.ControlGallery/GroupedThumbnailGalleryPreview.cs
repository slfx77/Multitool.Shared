using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises real native group headers, covariance, virtualization and no-artwork audio tiles.</summary>
internal sealed class GroupedThumbnailGalleryPreview : IAsyncDisposable
{
    private readonly ThumbnailGallery _gallery = new() { ViewMode = BrowserViewMode.List };
    private readonly BrowserFilterToolbar _toolbar = new();
    private readonly BrowserFilterController<ThumbnailGroup> _groups = new(static group => new[] { group.DisplayName });
    private readonly LocalizationController _localization;
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private IReadOnlyList<GalleryAudioGroup> _adapters = [];
    private IReadOnlyList<GalleryAudioThumbnailItem> _previous = [];
    private object? _nativeSource;
    private int _generation;
    private int _headerRequests;
    private int _thumbnailRequests;
    private int _unexpectedArtworkRequests;
    private int _selectionChanges;
    private long _projectionRevision;
    private bool _updating;
    private bool _disposed;
    private Task? _disposeTask;
    private ThumbnailLoader<int>? _loader;

    /// <summary>Mounts the same production gallery and toolbar around a bounded synthetic grouped source.</summary>
    /// <param name="localization">The window-owned live display controller.</param>
    internal GroupedThumbnailGalleryPreview(LocalizationController localization)
    {
        _localization = localization;
        View = new Grid { Padding = new Thickness(24), RowSpacing = 12, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(View, "Gallery.AudioGroups.Pane");
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        View.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(Action("Gallery.AudioGroups.Replace", OnReplace));
        actions.Children.Add(Action("Gallery.AudioGroups.Language", OnLanguage));
        actions.Children.Add(Action("Gallery.AudioGroups.Inspect", OnInspect));
        View.Children.Add(actions);
        Grid.SetRow(_toolbar, 1);
        View.Children.Add(_toolbar);
        Grid.SetRow(_gallery, 2);
        View.Children.Add(_gallery);
        Grid.SetRow(_state, 3);
        View.Children.Add(_state);
        AutomationProperties.SetAutomationId(_state, "Gallery.AudioGroups.State");
        _gallery.SetGroupedSource(_groups.VisibleItems);
        _nativeSource = _gallery.ItemsView.ItemsSource;
        _gallery.GroupExpansionRequested += OnGroupExpansionRequested;
        _gallery.ThumbnailRequested += OnThumbnailRequested;
        _gallery.ItemsView.SelectionChanged += OnSelectionChanged;
        _toolbar.SearchChanged += OnSearchChanged;
        ((INotifyCollectionChanged)_groups.VisibleItems).CollectionChanged += OnProjectionChanged;
        _localization.Language.Changed += OnLanguageChanged;
        View.Loaded += OnLoaded;
        _ = _toolbar.InitializeAsync(_gallery, localization);
        ReplaceSource();
    }

    /// <summary>The retained native pane owned by the control-gallery window.</summary>
    internal Grid View { get; }

    /// <summary>Creates a live localized fixture action with a stable automation identifier.</summary>
    /// <param name="key">The display-catalog key and invariant automation identifier.</param>
    /// <param name="handler">The bounded fixture action.</param>
    /// <returns>A themed native button using the existing window catalog.</returns>
    private Button Action(string key, RoutedEventHandler handler)
    {
        var button = new Button();
        _localization.Bind(button, ContentControl.ContentProperty, key);
        AutomationProperties.SetAutomationId(button, key);
        button.Click += handler;
        return button;
    }

    /// <summary>Creates new source occurrences while retaining the same native source view and toolbar.</summary>
    private void ReplaceSource()
    {
        if (_disposed) return;
        _updating = true;
        try
        {
            _previous = _adapters.SelectMany(adapter => adapter.Items).ToArray();
            _groups.ReplaceItems([]);
            foreach (var adapter in _adapters)
            {
                ((INotifyCollectionChanged)adapter.Filter.VisibleItems).CollectionChanged -= OnProjectionChanged;
                adapter.Dispose();
            }
            var language = _localization.Language;
            var generation = ++_generation;
            BeginArtworkSession();
            _adapters = new[]
            {
                new GalleryAudioGroup(language, generation, 0, "duplicate-container.omt", 512, true, artworkOnFinalEntry: true),
                new GalleryAudioGroup(language, generation, 1000, "duplicate-container.omt", 8, false),
                new GalleryAudioGroup(language, generation, 2000, "empty-container.omt", 0, false),
                new GalleryAudioGroup(language, generation, 3000, "deferred-container.omt", 0, false, true)
            };
            _adapters[2].Group.CanExpand = false;
            _adapters[1].PrependRepeatedLeaf(_adapters[0].Items[^1]);
            foreach (var adapter in _adapters)
                ((INotifyCollectionChanged)adapter.Filter.VisibleItems).CollectionChanged += OnProjectionChanged;
            _groups.ReplaceItems(_adapters.Select(adapter => adapter.Group));
            ApplyFilter();
            _gallery.ResetScrollPositions();
        }
        finally { _updating = false; }
        Inspect();
    }

    /// <summary>Uses the production controller for both typed leaf queries and visible native groups.</summary>
    private void ApplyFilter()
    {
        if (_disposed) return;
        var previousUpdating = _updating;
        _updating = true;
        var selected = _gallery.ItemsView.SelectedItem;
        try
        {
            var query = _toolbar.Query;
            var searching = !string.IsNullOrWhiteSpace(query);
            foreach (var adapter in _adapters)
                adapter.Filter.SetFilter(query, !searching && !adapter.Group.IsExpanded ? static _ => false : null);
            _groups.SetFilter(string.Empty, group => !searching ||
                group.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) || group.Items.Any());
            if (selected is GalleryAudioThumbnailItem item && _groups.VisibleItems.Any(group => group.Items.Any(leaf => ReferenceEquals(leaf, item))))
                _gallery.ItemsView.SelectedItem = item;
        }
        finally { _updating = previousUpdating; }
        Inspect();
    }

    /// <summary>Records header activation separately, then changes the caller-owned expansion and projection.</summary>
    /// <param name="sender">The production grouped gallery.</param>
    /// <param name="group">The current group object requested by the native header.</param>
    private void OnGroupExpansionRequested(object? sender, ThumbnailGroup group)
    {
        var adapter = _adapters.FirstOrDefault(candidate => ReferenceEquals(candidate.Group, group));
        if (_disposed || adapter is null) return;
        _headerRequests++;
        group.IsExpanded = !group.IsExpanded;
        if (group.IsExpanded) adapter.Populate();
        ApplyFilter();
    }

    /// <summary>Routes the one artwork-capable fixture leaf through the production loader and records unexpected requests.</summary>
    /// <param name="sender">The production gallery.</param>
    /// <param name="tile">The actual realized fixture tile.</param>
    private void OnThumbnailRequested(object? sender, ThumbnailTile tile)
    {
        _thumbnailRequests++;
        if (tile is GalleryAudioThumbnailItem { HasArtwork: true } artwork) _loader?.Request(artwork);
        else _unexpectedArtworkRequests++;
    }

    /// <summary>Initializes the existing bounded loader using the real native window scale.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        View.Loaded -= OnLoaded;
        if (_disposed) return;
        var scale = View.XamlRoot?.RasterizationScale ?? 1;
        _loader = new ThumbnailLoader<int>(View.DispatcherQueue,
            (int)Math.Round(ThumbnailGallery.ThumbnailCellDips * scale), scale);
        BeginArtworkSession();
    }

    /// <summary>Retires previous generated work through the existing loader's exact session identity and cancellation.</summary>
    private void BeginArtworkSession()
    {
        var generation = _generation;
        _loader?.BeginSession((reference, cellPixels, token) => GenerateArtwork(reference, generation, cellPixels, token));
    }

    /// <summary>Generates one bounded solid-color RGBA image for the repeated synthetic occurrence.</summary>
    /// <param name="reference">The stable occurrence number; only 511 advertises artwork.</param>
    /// <param name="generation">The source generation controlling its visible color.</param>
    /// <param name="cellPixels">The production loader's device-pixel request.</param>
    /// <param name="cancellationToken">The production thumbnail session's retirement token.</param>
    /// <returns>Owned straight-alpha pixels, or null for a request outside the fixture's admitted artwork.</returns>
    private static DecodedImage? GenerateArtwork(int reference, int generation, int cellPixels, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (reference != 511) return null;
        var size = Math.Clamp(cellPixels, 1, 384);
        var pixels = new byte[checked(size * size * 4)];
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            pixels[offset] = (byte)((generation * 47) % 256);
            pixels[offset + 1] = 160;
            pixels[offset + 2] = 224;
            pixels[offset + 3] = 255;
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(size, size, pixels);
    }

    /// <summary>Records real native leaf selection while ignoring projection-induced changes.</summary>
    /// <param name="sender">The production gallery's retained GridView.</param>
    /// <param name="args">The actual native selection notification.</param>
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_updating) _selectionChanges++;
    }

    /// <summary>Applies current search text without constructing new leaf or group identities.</summary>
    private void OnSearchChanged(object? sender, EventArgs args)
    {
        var revision = _projectionRevision;
        ApplyFilter();
        if (!_disposed && revision != _projectionRevision) _gallery.ResetScrollPositions();
    }

    /// <summary>Observes actual projection changes so only changed query results reset scroll positions.</summary>
    /// <param name="sender">An existing typed leaf or outer-group projection.</param>
    /// <param name="args">A committed collection notification.</param>
    private void OnProjectionChanged(object? sender, NotifyCollectionChangedEventArgs args) => _projectionRevision++;

    /// <summary>Refreshes all retained metadata using the existing live language service.</summary>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_disposed) return;
        foreach (var adapter in _adapters) adapter.RefreshMetadata();
        Inspect();
    }

    /// <summary>Exercises current-source replacement through the fixture's real observable collections.</summary>
    private void OnReplace(object sender, RoutedEventArgs args) => ReplaceSource();
    /// <summary>Changes language without replacing any native view, group or tile.</summary>
    private void OnLanguage(object sender, RoutedEventArgs args) =>
        _localization.Language.SetLanguage(_localization.Language.IsPseudoLocalized ? "en-US" : "qps-ploc");
    /// <summary>Reads actual native and adapter state after layout or interaction.</summary>
    private void OnInspect(object sender, RoutedEventArgs args) => Inspect();

    /// <summary>Publishes observations, not an automatic parity verdict, for bounded native acceptance checks.</summary>
    private void Inspect()
    {
        var items = _adapters.SelectMany(adapter => adapter.Items).ToArray();
        var originals = new HashSet<ThumbnailTile>(items, ReferenceEqualityComparer.Instance);
        var selected = _gallery.ItemsView.SelectedItem as GalleryAudioThumbnailItem;
        var visible = _groups.VisibleItems.SelectMany(group => group.Items).ToArray();
        var repeated = _adapters.Count > 0 ? _adapters[0].Items[^1] : null;
        var repeatedContainers = 0;
        for (var index = 0; index < _gallery.ItemsView.Items.Count; index++)
            if (ReferenceEquals(_gallery.ItemsView.Items[index], repeated) &&
                _gallery.ItemsView.ContainerFromIndex(index) is FrameworkElement { IsLoaded: true }) repeatedContainers++;
        _state.Text = FormattableString.Invariant($"generation={_generation};mode={_gallery.ViewMode};groups={_groups.VisibleItems.Count};emptyHeaders={_groups.VisibleItems.Count(group => !group.Items.Any())};projected={visible.Length};nativeItems={_gallery.ItemsView.Items.Count};sourceRetained={ReferenceEquals(_nativeSource, _gallery.ItemsView.ItemsSource)};originalLeaves={visible.All(originals.Contains)};typedNotifications={_adapters.All(adapter => ReferenceEquals(adapter.Group.Items, adapter.Filter.VisibleItems))};realized={originals.Count(item => item.IsRealized)};checked={originals.Count(item => item.IsChecked)};requests={_thumbnailRequests};unexpectedNoArtRequests={_unexpectedArtworkRequests};headerRequests={_headerRequests};selectionChanges={_selectionChanges};selected={selected?.Reference ?? -1};selectedGeneration={selected?.Generation ?? -1};repeatedPresentations={visible.Count(item => ReferenceEquals(item, repeated))};repeatedNativeContainers={repeatedContainers};repeatedRealized={repeated?.IsRealized == true};repeatedBitmap={repeated?.Thumbnail is not null};previousRealized={_previous.Count(item => item.IsRealized)};previousBitmaps={_previous.Count(item => item.Thumbnail is not null)}");
    }

    /// <summary>Retains the asynchronous disposal result, including any preference-drain failure.</summary>
    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeCoreAsync());

    /// <summary>Detaches native grouping before releasing filter references and the existing shared toolbar.</summary>
    private async Task DisposeCoreAsync()
    {
        _disposed = true;
        View.Loaded -= OnLoaded;
        _loader?.Dispose();
        _toolbar.SearchChanged -= OnSearchChanged;
        ((INotifyCollectionChanged)_groups.VisibleItems).CollectionChanged -= OnProjectionChanged;
        _localization.Language.Changed -= OnLanguageChanged;
        _gallery.GroupExpansionRequested -= OnGroupExpansionRequested;
        _gallery.ThumbnailRequested -= OnThumbnailRequested;
        _gallery.ItemsView.SelectionChanged -= OnSelectionChanged;
        try { await _toolbar.DisposeAsync(); }
        finally
        {
            _gallery.Dispose();
            _groups.Dispose();
            foreach (var adapter in _adapters)
            {
                ((INotifyCollectionChanged)adapter.Filter.VisibleItems).CollectionChanged -= OnProjectionChanged;
                adapter.Dispose();
            }
        }
    }
}
