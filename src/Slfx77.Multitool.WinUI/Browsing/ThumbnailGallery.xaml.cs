using Slfx77.Multitool.WinUI.Styles;
using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Presents AWT's virtualized thumbnail tiles with shared container and bitmap lifecycle.</summary>
/// <remarks>
///     Each tile belongs to one gallery. Source decoding and export selection remain separate from native preview
///     focus.
/// </remarks>
public sealed partial class ThumbnailGallery : UserControl, IDisposable
{
    /// <summary>The source-art cell size in device-independent pixels, before label and container spacing.</summary>
    public const int ThumbnailCellDips = 96;

    /// <summary>Largest ordinary file tile in DIPs. Picture producers can decode once for all slider positions.</summary>
    public static double MaximumFileArtworkDips => ThumbnailSize.Width(ThumbnailSize.FileWidth, ThumbnailSize.MaximumStep);

    /// <summary>Decode bound for still pictures across all Files slider sizes, capped at 4 MiB of RGBA.</summary>
    /// <param name="scale">The gallery's current rasterization scale.</param>
    /// <returns>The longest decoded edge in physical pixels.</returns>
    public static int FileArtworkPixels(double scale) => ThumbnailSize.FileArtworkPixels(scale);

    private readonly ThumbnailGalleryFocus _focus;
    private readonly ThumbnailGalleryScale _scale;
    private bool _disposed;
    private bool _measuresUnrealizedRows = true;
    private bool _requestsThumbnailsInList;

    /// <summary>Creates the retained native gallery and its owned lifecycle collaborators.</summary>
    public ThumbnailGallery()
    {
        _focus = new ThumbnailGalleryFocus(this);
        _scale = new ThumbnailGalleryScale(this);
        Groups = new ThumbnailGalleryGroups(this);
        Realization = new ThumbnailGalleryItems(this);
        Interaction = new ThumbnailGalleryInteraction(this);
        Table = new ThumbnailGalleryTable(this);
        Viewport = new ThumbnailGalleryViewport(this);
        ViewOrder = new ThumbnailGalleryViewOrder(this);
        InitializeComponent();
        Table.Initialize();
        Groups.Initialize();
        Realization.ObserveSource();
        // Attach before consumer handlers so a composed menu handles the gesture first.
        Interaction.Attach();
        Viewport.AttachInput();
        Tiles.Loaded += OnTilesLoaded;
        Tiles.Unloaded += OnTilesUnloaded;
    }

    internal bool IsDisposed => _disposed;

    /// <summary>Says "No matches" in the empty list while a search or filter leaves nothing.</summary>
    /// <remarks>The shared table calls this itself; a browser that filters its own items calls it after each change.</remarks>
    /// <param name="localization">The window's display language.</param>
    /// <param name="show">Whether the search or filter left nothing.</param>
    public void ShowNoMatches(LocalizationController localization, bool show)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (show && NoMatches.Text.Length == 0)
        {
            localization.BindShared(NoMatches, TextBlock.TextProperty, "Browser.NoMatches");
        }

        NoMatches.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }
    internal ThumbnailGalleryGroups Groups { get; }
    internal ThumbnailGalleryItems Realization { get; }
    internal ThumbnailGalleryInteraction Interaction { get; }
    internal bool UsesPortraitTiles { get; private set; }

    internal void UsePortraitTiles() => ConfigureExploreTiles(104, true);

    /// <summary>Whether a file tile without a picture shows its type's box or its glyph; a container has a card of its own.</summary>
    internal static Visibility TypeBox(Visibility placeholder, string type, bool container, bool box) =>
        placeholder == Visibility.Visible && !ShowsCard(type, container) && type.Length > 0 == box ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether a tile without a picture shows the card of an archive or another file that opens like a folder.</summary>
    internal static Visibility ContainerCard(Visibility placeholder, string type, bool container) =>
        placeholder == Visibility.Visible && ShowsCard(type, container) ? Visibility.Visible : Visibility.Collapsed;

    private static bool ShowsCard(string type, bool container) => container && type.Length > 0;

    private bool _wideArtwork;
    internal string TileTemplateKey => _wideArtwork ? "FileTemplate" : UsesPortraitTiles ? "PortraitTemplate" : "ThumbnailTemplate";

    private const double SquareCardText = 39;
    private double _minimumTileWidth = 138;

    private bool _squareArtwork;
    private double _tileInset;

    /// <summary>Fits whole Explorer-style cards into each row, preserving hover checks and gallery scaling.</summary>
    /// <param name="minimumWidth">The narrowest card with its gap.</param>
    /// <param name="squareArtwork">Whether the picture stays a square as the card grows, as for people and models.</param>
    /// <param name="inset">The free space at the start and the end of the cards, for a pane that does not add it.</param>
    public void UseExploreTiles(double minimumWidth = 146, bool squareArtwork = false, double inset = 0)
    {
        _squareArtwork = squareArtwork;
        _tileInset = inset;
        ConfigureExploreTiles(minimumWidth, false);
    }

    private void ConfigureExploreTiles(double minimumWidth, bool portrait)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumWidth);
        if (!double.IsFinite(minimumWidth))
        {
            throw new ArgumentOutOfRangeException(nameof(minimumWidth));
        }
        _minimumTileWidth = minimumWidth;
        UsesPortraitTiles = true;
        _wideArtwork = !portrait;
        Table.TilePadding = portrait ? new Thickness(2) : new Thickness(_tileInset, 0, 0, _tileInset);
        if (_wideArtwork)
        {
            Table.TileContainerStyle = (Style)Resources["FileContainerStyle"];
            ItemsView.Resources["GridViewItemSelectedInnerBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            ItemsView.Resources["GridViewItemSelectedBorderThickness"] = new Thickness(1);
            ItemsView.Resources["GridViewItemSelectedBorderBrush"] = ThemeBrush.Create(ItemsView, "ExploreAccentBrush");
            foreach (string state in new[] { "", "PointerOver", "Pressed" })
            {
                ItemsView.Resources["GridViewItemBackgroundSelected" + state] = ThemeBrush.Create(ItemsView, "ExploreTileSelectedBrush");
            }
        }
        Table.ApplyMode(ViewMode);
    }

    internal int ThumbnailSizeStep { get; private set; } = 4;

    internal void SetThumbnailSize(int step)
    {
        ThumbnailSizeStep = step;
        if (Tiles.ItemsPanelRoot is ItemsWrapGrid panel)
        {
            FitPortraitColumns(panel);
        }
    }

    private void OnPortraitPanelLoaded(object sender, RoutedEventArgs args) =>
        FitPortraitColumns((ItemsWrapGrid)sender);

    private void OnPortraitPanelSizeChanged(object sender, SizeChangedEventArgs args) =>
        FitPortraitColumns((ItemsWrapGrid)sender);

    private void FitPortraitColumns(ItemsWrapGrid panel)
    {
        // Reserve the scrollbar even when it is hidden, so scrolling never reflows a portrait row.
        var width = Tiles.ActualWidth - Tiles.Padding.Left - Tiles.Padding.Right - (_wideArtwork ? 4 : 14);
        if (width < 1)
        {
            return;
        }
        var normal = UsesPortraitTiles ? _minimumTileWidth : ThumbnailSize.FileWidth;
        var target = ThumbnailSize.Width(normal, ThumbnailSizeStep);
        var columns = Math.Max(1, Math.Floor(width / target));
        var cell = UsesPortraitTiles ? Math.Floor(width / columns) : target;
        var height = (UsesPortraitTiles, _wideArtwork, _squareArtwork) switch
        {
            (false, _, _) => cell + 24,
            (_, false, _) => cell + 40,
            (_, _, true) => cell + SquareCardText,
            _ => Math.Max(116, 196 + target - normal)
        };
        if (panel.ItemWidth != cell)
        {
            panel.ItemWidth = cell;
        }
        if (panel.ItemHeight != height)
        {
            panel.ItemHeight = height;
        }
    }

    internal ThumbnailGalleryTable Table { get; }
    internal ThumbnailGalleryViewport Viewport { get; }

    /// <summary>Publishes the visible item range that orders this gallery's waiting thumbnail work.</summary>
    internal ThumbnailGalleryViewOrder ViewOrder { get; }

    internal ContentControl HeaderHost => ListHeaderHost;
    internal Border TileClip => TilesClip;
    internal Grid HeaderViewport => ListHeaderViewport;
    internal ColumnDefinition HeaderColumn => ListHeaderColumn;
    internal TranslateTransform HeaderTranslation => ListHeaderTranslation;
    internal bool HasItemContextHandlers => ItemContextRequested is not null;
    internal bool HasItemActivationHandlers => ItemActivated is not null;
    internal bool RequestsThumbnails => ViewMode == BrowserViewMode.Thumbnails || _requestsThumbnailsInList;
    internal double TableHorizontalOffset => Viewport.HorizontalOffset;

    /// <summary>The native view used for source binding, preview focus, keyboard navigation and scrolling.</summary>
    public GridView ItemsView => Tiles;

    /// <summary>The retained preview item, including an item temporarily hidden by a visibility filter.</summary>
    public ThumbnailTile? PreviewFocusedItem => _focus.FocusedItem;

    /// <summary>The current valid display scale, or the last known scale while unmounted.</summary>
    public double ThumbnailScale => _scale.Value;

    /// <summary>Reports actual mounted display-scale changes; consumers retire and replace their artwork.</summary>
    public event EventHandler? ThumbnailScaleChanged;

    /// <summary>Provides an application's column schema while reusing the gallery's native table and lifecycle.</summary>
    /// <remarks>
    ///     The List template receives the same tile objects used by the thumbnail layout. Null uses the shared two-line
    ///     list row.
    /// </remarks>
    public DataTemplate? ListItemTemplate
    {
        get => Table.ItemTemplate;
        set => Table.ItemTemplate = value;
    }

    /// <summary>A shared table's item container in List mode, flush with the gallery's edges; null keeps the tile container.</summary>
    internal Style? RowContainerStyle
    {
        get => Table.RowContainerStyle;
        set => Table.RowContainerStyle = value;
    }

    /// <summary>A shared table's Thumbnail-mode item template for its rows, or null for the gallery's own tile.</summary>
    internal DataTemplate? ThumbnailItemTemplate
    {
        get => Table.ThumbnailItemTemplate;
        set => Table.ThumbnailItemTemplate = value;
    }

    /// <summary>The gallery's own tile template, which a shared table draws each row's tile with.</summary>
    internal DataTemplate TileTemplate => Table.TileTemplate;

    /// <summary>
    ///     Maps an item of a shared table's source, which is the table's row rather than a tile, to the tile that row
    ///     shows, or null for a row without one; null when the items are tiles. Set it before the source.
    /// </summary>
    internal Func<object?, ThumbnailTile?>? TileResolver { get; set; }

    /// <summary>The tile an item shows: the item itself when it is a tile, else the shared table's tile for its row.</summary>
    /// <param name="item">An item of the source, or null.</param>
    /// <returns>The tile, or null for an item without one.</returns>
    internal ThumbnailTile? TileOf(object? item) => item as ThumbnailTile ?? TileResolver?.Invoke(item);

    /// <summary>Whether selecting an item also reveals its unchecked thumbnail checkbox after focus leaves.</summary>
    /// <remarks>Pointer and keyboard focus still reveal the checkbox. Checked items and list checkboxes stay visible.</remarks>
    public bool RevealUncheckedCheckForSelection
    {
        get => _revealUncheckedCheckForSelection;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_revealUncheckedCheckForSelection == value)
            {
                return;
            }
            _revealUncheckedCheckForSelection = value;
            Interaction.RefreshSelectedCheck();
        }
    }

    private bool _revealUncheckedCheckForSelection = true;

    /// <summary>Whether a requested column fit measures all source rows, including unrealized rows; defaults to true.</summary>
    /// <remarks>
    ///     Set false for a lazy source to measure only the header and realized cells. This does not change
    ///     selection, row membership, sorting or native virtualization. A table host can independently disable the scan.
    /// </remarks>
    public bool MeasuresUnrealizedRows
    {
        get => _measuresUnrealizedRows;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _measuresUnrealizedRows = value;
        }
    }

    /// <summary>The retained column header displayed only in List mode.</summary>
    /// <remarks>
    ///     The caller owns column definitions and commands; the shared table behavior supplies resizing, sorting and
    ///     copying.
    /// </remarks>
    public UIElement? ListHeader
    {
        get => Table.Header;
        set => Table.Header = value;
    }

    /// <summary>The current virtualized presentation of the same source and selected item.</summary>
    /// <remarks>
    ///     Changing layout never replaces ItemsSource or raises a new preview selection. Each mode retains
    ///     its own viewport qualification through provisional native extent changes. Structural or template changes
    ///     invalidate that qualification; a genuinely changed viewport permits normal offset clamping.
    /// </remarks>
    public BrowserViewMode ViewMode
    {
        get => Viewport.Mode;
        set => Viewport.ChangeMode(value);
    }

    /// <summary>Whether List mode realizes tiles and raises <see cref="ThumbnailRequested" /> as Thumbnail mode does.</summary>
    /// <remarks>
    ///     False by default: rows request no artwork and hold no bitmap. Enable it when a list template shows loader
    ///     results, such as artwork or inspected media metadata. Changing it in List mode applies to the rows already
    ///     realized: true realizes each one and requests it once, false releases every realized bitmap. Recycling,
    ///     source replacement and mode changes release realized tiles exactly as in Thumbnail mode, which this value does
    ///     not affect.
    /// </remarks>
    public bool RequestsThumbnailsInList
    {
        get => _requestsThumbnailsInList;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_requestsThumbnailsInList == value)
            {
                return;
            }

            _requestsThumbnailsInList = value;
            if (ViewMode != BrowserViewMode.List)
            {
                return;
            }

            if (value)
            {
                Realization.RequestRealizedContainers();
            }
            else
            {
                Realization.ReleaseRealizedTiles();
            }
        }
    }

    /// <summary>Adopts the native gallery's preview selection while borrowing application-specific admission rules.</summary>
    /// <param name="isSelectionSuppressed">
    ///     Whether a projection, type update or retired adapter must ignore transient
    ///     selection.
    /// </param>
    /// <param name="isCurrentItem">
    ///     Checks exact current-source membership; it must not reject an item merely because search
    ///     hides it.
    /// </param>
    /// <exception cref="ArgumentNullException">An admission callback is null.</exception>
    /// <exception cref="ObjectDisposedException">The gallery is retired.</exception>
    /// <remarks>
    ///     Call on the owning UI thread after the adapter and its projection exist. Existing consumers remain
    ///     unchanged unless they configure this behavior and replace their own native preview-selection handlers.
    ///     Reconfiguration replaces borrowed callbacks and invalidates queued restoration without dispatching an
    ///     initial preview. Source replacement must explicitly call ClearPreviewFocus; projection resets retain focus.
    /// </remarks>
    public void ConfigurePreviewFocus(Func<bool> isSelectionSuppressed, Predicate<ThumbnailTile> isCurrentItem) =>
        _focus.ConfigurePreviewFocus(isSelectionSuppressed, isCurrentItem);

    /// <summary>Drops preview focus and native selection on explicit source replacement without requesting a preview.</summary>
    /// <remarks>
    ///     Call on the owning UI thread before releasing old adapter items. This does not change export checks,
    ///     playback or scrolling. A retired gallery is already clear, so repeated post-disposal calls are harmless.
    /// </remarks>
    public void ClearPreviewFocus() => _focus.ClearPreviewFocus();

    /// <summary>Restores a retained current occurrence synchronously without requesting another preview.</summary>
    /// <returns>Whether the still-current exact retained item is selected in the native projection.</returns>
    /// <remarks>
    ///     Call on the owning UI thread before an explicit reveal requests scrolling or keyboard focus.
    ///     This bypasses transient selection-suppression and mount checks, but still requires current-source admission,
    ///     exact native item membership and unchanged focus authority. It does not explicitly scroll or focus the view.
    ///     Hidden items, cleared focus and retired sources return false without changing retained focus.
    /// </remarks>
    public bool RestorePreviewFocus() => _focus.RestorePreviewFocus();

    /// <summary>Rebinds retained preview focus when its presentation wrapper changes for the same source occurrence.</summary>
    /// <param name="previous">The exact currently retained wrapper, including a hidden or unmounted item.</param>
    /// <param name="replacement">The new wrapper already installed in the adapter's current-source membership.</param>
    /// <returns>Whether the unchanged retained occurrence was rebound to the admitted replacement.</returns>
    /// <exception cref="ArgumentNullException">Either wrapper is null.</exception>
    /// <remarks>
    ///     The caller proves that both wrappers represent the same original asset and archive occurrence.
    ///     The current-item predicate must independently reject source retirement; transient selection suppression is
    ///     not consulted. Rebinding invalidates queued old-wrapper restoration and emits no preview notification.
    ///     Visibility and mounting do not prevent semantic rebinding; native selection restores after publication.
    /// </remarks>
    public bool RebindPreviewFocus(ThumbnailTile previous, ThumbnailTile replacement) =>
        _focus.RebindPreviewFocus(previous, replacement);

    /// <summary>Coalesces native selection restoration after the current projection or layout finishes updating.</summary>
    /// <remarks>
    ///     The owning UI queue restores only a still-current, visible exact item reference. A newer selection,
    ///     clear, reconfiguration, unload or disposal invalidates the queued request. Restoration does not explicitly
    ///     move keyboard focus or request scrolling; native selection behavior is retained. No preview notification is
    ///     repeated. Unmounted galleries restore after their next load.
    /// </remarks>
    public void QueuePreviewFocusRestore() => _focus.QueuePreviewFocusRestore();

    /// <summary>Presents existing group and leaf objects through the native grouped view.</summary>
    /// <param name="groups">
    ///     A repeatable UI-thread collection; observable outer and leaf collections retain their exact
    ///     notification identities.
    /// </param>
    /// <remarks>
    ///     The caller owns filtering, expansion and assets. Empty groups keep their headers. Mode changes retain
    ///     this source. Setting the same source is a no-op; replace observable contents to change its projection.
    ///     Native binding or source-enumeration failures propagate; this method does not promise rollback of native callbacks.
    /// </remarks>
    public void SetGroupedSource(IEnumerable<ThumbnailGroup> groups) => Groups.SetGroupedSource(groups);

    /// <summary>Detaches grouped presentation so the caller can reuse the same gallery with a flat source.</summary>
    /// <remarks>Assets and source collections remain caller-owned. An active grouped native source is cleared.</remarks>
    public void ClearGroupedSource() => Groups.ClearGroupedSource();

    /// <summary>Initializes a custom list template's check using the same nullable state as built-in templates.</summary>
    /// <param name="checkBox">The realized checkbox whose CheckBoxState binding supplies its display value.</param>
    /// <exception cref="ArgumentNullException">The checkbox is null.</exception>
    /// <remarks>Call from the custom template's Loaded handler on the owning UI thread.</remarks>
    public void InitializeExportCheck(CheckBox checkBox) => Interaction.InitializeExportCheck(checkBox);

    /// <summary>Applies a custom list template's user check through current membership and recycled-container validation.</summary>
    /// <param name="checkBox">The activating checkbox hosted beneath this gallery's current native item view.</param>
    /// <exception cref="ArgumentNullException">The checkbox is null.</exception>
    /// <remarks>
    ///     Call from the custom template's Click handler. The captured adapter validates its source authority;
    ///     this gallery rejects obsolete visuals and restores committed state even when that adapter throws.
    /// </remarks>
    public void ApplyExportCheck(CheckBox checkBox) => Interaction.ApplyExportCheck(checkBox);

    /// <summary>Publishes immutable item replacements and selection rebinding without moving the current viewport.</summary>
    /// <param name="publication">
    ///     Synchronous publication retaining membership, ordering and row geometry on the owning UI
    ///     thread.
    /// </param>
    /// <exception cref="ArgumentNullException">The publication is null.</exception>
    /// <exception cref="InvalidOperationException">Another preserved publication is running.</exception>
    /// <exception cref="ObjectDisposedException">The gallery is retired.</exception>
    /// <remarks>
    ///     Uses the existing native scroll host and pending layout restoration. The other mode's position remains
    ///     unchanged. Source replacement, structural notifications, explicit reset, mode changes, unmounting,
    ///     disposal or subsequent pointer/keyboard navigation invalidate the captured position. The existing
    ///     layout observer waits through provisional extent contraction while the viewport is unchanged;
    ///     a changed viewport permits normal clamping. Geometry-changing updates, ordinary search and source
    ///     changes must remain outside this scope. Publication failures propagate without rollback;
    ///     failure to schedule restoration cannot replace the original publication exception.
    /// </remarks>
    public void PublishPreservingView(Action publication) => Viewport.PublishPreservingView(publication);

    /// <summary>Starts new source or filter results at the beginning in both layouts.</summary>
    public void ResetScrollPositions() => Viewport.ResetScrollPositions();

    /// <summary>Supplies finite column geometry without changing the caller's authored or resized column definitions.</summary>
    /// <param name="header">The exact schema header already owned by this gallery.</param>
    /// <param name="minimumWidth">The sum of fixed widths and minimum fluid widths, including column gaps.</param>
    /// <param name="leadingInset">A measured row's cell origin, or null to retain it while rows are unrealized.</param>
    /// <param name="trailingInset">Measured padding beyond the last cell, or null to retain the preceding geometry.</param>
    /// <returns>Whether the current mode uses this table geometry.</returns>
    internal bool UpdateTableLayout(Grid header, double minimumWidth, double? leadingInset, double? trailingInset) =>
        Table.UpdateTableLayout(header, minimumWidth, leadingInset, trailingInset);

    /// <summary>Releases only the geometry supplied by the table that is being unmounted.</summary>
    /// <param name="header">The retiring table's borrowed header.</param>
    internal void DetachTableLayout(Grid header) => Table.Detach(header);

    /// <summary>Accepts the cell Copy factory of a mounted shared table whose item view is this gallery's.</summary>
    /// <param name="factory">Creates localized cell or keyboard column copying, or returns null.</param>
    /// <remarks>Only List-mode gestures that this gallery composes call the factory.</remarks>
    internal void AttachTableCopy(Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> factory) =>
        Interaction.AttachTableCopy(factory);

    /// <summary>Releases a table's Copy factory when that table stops; a later attachment is retained.</summary>
    /// <param name="factory">The exact factory the stopping table attached.</param>
    internal void DetachTableCopy(Func<ContextRequestedEventArgs, MenuFlyoutItemBase?> factory) =>
        Interaction.DetachTableCopy(factory);

    /// <summary>Tells an owning table that this gallery composes the menu for a gesture inside one of its tiles.</summary>
    /// <param name="source">The original source of the table's pointer gesture.</param>
    /// <returns>
    ///     True while handlers are attached and the source lies inside a tile container of this view, including a stale
    ///     one that the gallery deliberately leaves without a menu; group headers stay with the table.
    /// </returns>
    internal bool HandlesItemContext(DependencyObject? source) => Interaction.HandlesItemContext(source);

    /// <summary>Validates a table's captured row against current tile membership, including deferred group updates.</summary>
    /// <param name="container">The realized native row captured when the menu opened.</param>
    /// <param name="item">The exact tile object whose displayed text was captured.</param>
    /// <param name="originalSource">The table's borrowed source, used only after gallery retirement.</param>
    /// <returns>Whether the row still holds that tile. A retired gallery preserves the table's source membership check.</returns>
    internal bool IsCurrentTableItem(FrameworkElement container, object item, IEnumerable? originalSource) =>
        Interaction.IsCurrentTableItem(container, item, originalSource);

    /// <summary>Reports one newly admitted preview item after its exact reference has become the retained focus.</summary>
    /// <remarks>
    ///     Restoration, deselection, filtering, clearing and repeated selection of the same item do not report
    ///     another preview request. Consumer notification failures propagate after focus has been committed.
    /// </remarks>
    public event EventHandler<ThumbnailTile>? PreviewFocusChanged;

    /// <summary>Raised after a presentation change; source ownership and export checks are unchanged.</summary>
    public event EventHandler? ViewModeChanged;

    /// <summary>Requests thumbnail work after a current tile's normal template-binding phase.</summary>
    /// <remarks>The application connects its typed shared thumbnail loader; recycling never changes export selection.</remarks>
    public event EventHandler<ThumbnailTile>? ThumbnailRequested;

    /// <summary>Requests an application-owned expansion change without selecting or previewing a leaf.</summary>
    public event EventHandler<ThumbnailGroup>? GroupExpansionRequested;

    /// <summary>Collects application commands for a context gesture on one current tile, in either presentation.</summary>
    /// <remarks>
    ///     Raised on the UI thread for a right-click, press and hold, Shift+F10 or the Menu key, after the gesture's tile
    ///     passes the same current-membership and recycled-container checks as <see cref="ApplyExportCheck" />; a stale
    ///     visual or replaced source raises nothing. The gallery shows one menu of the added items, at the pointer or
    ///     beside the focused tile, and marks the gesture handled. When a shared table owns this gallery's item view, a
    ///     pointer gesture in List mode appends that table's localized Copy after a separator, and the table opens no
    ///     menu of its own for tiles. Nothing is shown when no entry exists. Selection, preview and export checks are
    ///     never changed.
    /// </remarks>
    public event EventHandler<ThumbnailContextRequestedEventArgs>? ItemContextRequested;

    /// <summary>Reports a double-click, double-tap or Enter on one current tile, in either presentation.</summary>
    /// <remarks>
    ///     Raised on the UI thread after the same current-membership checks as a context gesture. The application decides
    ///     what opening means, such as showing a container's contents. Checks and other buttons inside a tile keep their
    ///     own gestures. Preview focus and export checks are not changed by the gallery.
    /// </remarks>
    public event EventHandler<ThumbnailTile>? ItemActivated;

    internal void RaiseItemActivated(ThumbnailTile item) => ItemActivated?.Invoke(this, item);
    internal void RaisePreviewFocusChanged(ThumbnailTile item) => PreviewFocusChanged?.Invoke(this, item);
    internal void RaiseThumbnailRequested(ThumbnailTile item) => ThumbnailRequested?.Invoke(this, item);
    internal void RaiseGroupExpansionRequested(ThumbnailGroup group) => GroupExpansionRequested?.Invoke(this, group);
    internal void RaiseItemContextRequested(ThumbnailContextRequestedEventArgs args) =>
        ItemContextRequested?.Invoke(this, args);
    internal void RaiseThumbnailScaleChanged() => ThumbnailScaleChanged?.Invoke(this, EventArgs.Empty);
    internal void RaiseViewModeChanged() => ViewModeChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Retires handlers before releasing grouped projections and realized bitmap references.</summary>
    /// <remarks>The caller retires its source loader first. Repeated disposal is harmless.</remarks>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _scale.Dispose();
        ThumbnailScaleChanged = null;
        _focus.Dispose();
        PreviewFocusChanged = null;
        Viewport.CancelScrollRestore();
        Tiles.ContainerContentChanging -= OnContainerContentChanging;
        Interaction.Dispose();
        Viewport.DetachInput();
        Tiles.Loaded -= OnTilesLoaded;
        Tiles.Unloaded -= OnTilesUnloaded;
        ViewOrder.Detach();
        Viewport.DetachScrollViewer();
        Table.DetachHeaderEvents();
        Realization.StopObservingSource();
        Groups.Detach();
        ThumbnailRequested = null;
        ViewModeChanged = null;
        GroupExpansionRequested = null;
        ItemContextRequested = null;
        ItemActivated = null;
        Realization.ReleaseRealizedTiles();
        Table.ClearPresentation();
    }

    private void OnTilesLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed)
        {
            return;
        }
        _scale.Observe();
        if (_disposed || !Tiles.IsLoaded)
        {
            return;
        }
        _focus.Mount();
        Viewport.ObserveScrollViewer();
        ViewOrder.Attach();
        Table.UpdateTableViewport();
        QueuePreviewFocusRestore();
    }

    private void OnTilesUnloaded(object sender, RoutedEventArgs args)
    {
        _scale.Detach();
        _focus.Unmount();
        ViewOrder.Detach();
        Viewport.CancelScrollRestore();
        Viewport.DetachScrollViewer();
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args) =>
        Realization.OnContainerContentChanging(sender, args);

    private void OnGroupHeaderClick(object sender, RoutedEventArgs args) => Groups.OnGroupHeaderClick(sender, args);

    private void OnCheckLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is CheckBox checkBox)
        {
            InitializeExportCheck(checkBox);
        }
    }

    private void OnCheckClick(object sender, RoutedEventArgs args)
    {
        if (sender is CheckBox checkBox)
        {
            ApplyExportCheck(checkBox);
        }
    }

    private void OnTilePointerEntered(object sender, PointerRoutedEventArgs args) =>
        Interaction.RevealCheck((sender as FrameworkElement)?.DataContext as ThumbnailTile);

    private void OnTilePointerExited(object sender, PointerRoutedEventArgs args) => Interaction.RevealCheck(null);

    private void OnTileCheckGotFocus(object sender, RoutedEventArgs args) =>
        Interaction.RevealFocusedCheck((sender as FrameworkElement)?.DataContext as ThumbnailTile);

    private void OnTileCheckLostFocus(object sender, RoutedEventArgs args) => Interaction.RevealFocusedCheck(null);

    private void OnHeaderViewportSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (!_disposed)
        {
            Table.UpdateTableViewport();
        }
    }
}
