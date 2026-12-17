using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Owns table templates, retained headers and finite horizontal layout geometry.</summary>
internal sealed class ThumbnailGalleryTable
{
    private readonly ThumbnailGallery _gallery;
    private readonly RectangleGeometry _headerClip = new();
    private TransitionCollection? _rowTransitions;
    private UIElement? _listHeader;
    private bool _showsHeader = true;
    private DataTemplate? _listItemTemplate;
    private Grid? _tableHeader;
    private double _tableExtentWidth;
    private double _tableLeadingInset;
    private double _tableMinimumWidth;
    private double _tableTrailingInset;
    private Style? _rowContainerStyle;
    private Style? _tileContainerStyle;
    private CornerRadius _tileCorners;
    private DataTemplate? _thumbnailItemTemplate;

    internal ThumbnailGalleryTable(ThumbnailGallery gallery) => _gallery = gallery;

    internal bool HasTableLayout => _gallery.ViewMode == BrowserViewMode.List &&
        _tableHeader is not null && ReferenceEquals(_tableHeader, _listHeader);

    internal double ExtentWidth => _tableExtentWidth;

    /// <summary>The room around the tiles in Thumbnail mode; <see cref="ApplyMode" /> applies a change.</summary>
    internal Thickness TilePadding { get; set; }

    /// <summary>The tiles' containers in Thumbnail mode; <see cref="ApplyMode" /> applies a change.</summary>
    internal Style? TileContainerStyle
    {
        set => _tileContainerStyle = value;
    }

    internal Style? RowContainerStyle
    {
        get => _rowContainerStyle;
        set
        {
            if (ReferenceEquals(_rowContainerStyle, value))
            {
                return;
            }
            _rowContainerStyle = value;
            if (_gallery.ViewMode == BrowserViewMode.List)
            {
                ShowContainer(BrowserViewMode.List);
            }
        }
    }

    /// <summary>The gallery's own tile, drawn for a tile and its export check in Thumbnail mode.</summary>
    internal DataTemplate TileTemplate => (DataTemplate)_gallery.Resources[_gallery.TileTemplateKey];

    internal void Initialize()
    {
        TilePadding = _gallery.ItemsView.Padding;
        _tileContainerStyle = _gallery.ItemsView.ItemContainerStyle;
        _tileCorners = _gallery.TileClip.CornerRadius;
        _tableLeadingInset = _gallery.ItemsView.Padding.Left;
        _tableTrailingInset = _gallery.ItemsView.Padding.Right;
    }

    internal void ApplyMode(BrowserViewMode mode)
    {
        // The default entrance slides 1-pixel row separators across fractional pixels.
        // Keep edits and reordering animated, and let the theme control thumbnail entrances.
        var view = _gallery.ItemsView;
        var local = view.ReadLocalValue(ItemsControl.ItemContainerTransitionsProperty);
        if (mode == BrowserViewMode.List && local == DependencyProperty.UnsetValue)
        {
            view.ItemContainerTransitions = _rowTransitions ??= new TransitionCollection
            {
                new AddDeleteThemeTransition(), new ContentThemeTransition(), new ReorderThemeTransition()
            };
        }
        else if (mode == BrowserViewMode.Thumbnails && _rowTransitions is not null && ReferenceEquals(local, _rowTransitions))
        {
            view.ClearValue(ItemsControl.ItemContainerTransitionsProperty);
        }

        ShowContainer(mode);
        _gallery.ItemsView.ItemsPanel = (ItemsPanelTemplate)_gallery.Resources[
            mode == BrowserViewMode.List ? "ListPanel" : _gallery.UsesPortraitTiles ? "PortraitPanel" : "ThumbnailPanel"];
        _gallery.ItemsView.ItemTemplate = mode == BrowserViewMode.List
            ? _listItemTemplate ?? (DataTemplate)_gallery.Resources["ListTemplate"]
            : _thumbnailItemTemplate ?? TileTemplate;
        UpdateListHeaderVisibility();
        UpdateTableViewport();
    }

    private void ShowContainer(BrowserViewMode mode)
    {
        bool flush = mode == BrowserViewMode.List && _rowContainerStyle is not null;
        var view = _gallery.ItemsView;
        view.Padding = flush ? new Thickness(0) : TilePadding;
        view.ItemContainerStyle = flush ? _rowContainerStyle : _tileContainerStyle;
        // The clip needs some corner radius (see ThumbnailGallery.xaml); one DIP keeps a table's corners square.
        _gallery.TileClip.CornerRadius = flush ? new CornerRadius(1) : _tileCorners;
    }

    internal void Detach(Grid header)
    {
        if (!ReferenceEquals(_tableHeader, header))
        {
            return;
        }
        if (HasTableLayout)
        {
            _gallery.Viewport.RememberDetachedTable();
        }
        DetachHeaderEvents();
        UpdateTableViewport();
    }

    internal void DetachHeaderEvents()
    {
        if (_tableHeader is { } header)
        {
            header.BringIntoViewRequested -= OnHeaderBringIntoViewRequested;
            _tableHeader = null;
        }
    }

    internal void ClearPresentation()
    {
        _gallery.HeaderHost.Content = null;
        _listHeader = null;
        if (_listItemTemplate is not null && ReferenceEquals(_gallery.ItemsView.ItemTemplate, _listItemTemplate))
        {
            _gallery.ItemsView.ClearValue(ItemsControl.ItemTemplateProperty);
        }
        _listItemTemplate = null;
        if (_thumbnailItemTemplate is not null &&
            ReferenceEquals(_gallery.ItemsView.ItemTemplate, _thumbnailItemTemplate))
        {
            _gallery.ItemsView.ClearValue(ItemsControl.ItemTemplateProperty);
        }
        _thumbnailItemTemplate = null;
    }

    /// <summary>
    ///     A shared table's Thumbnail-mode item template, for items that are the table's rows rather than tiles; null
    ///     draws the gallery's own tile. The table's template shows each row's tile with the gallery's tile template.
    /// </summary>
    internal DataTemplate? ThumbnailItemTemplate
    {
        get => _thumbnailItemTemplate;
        set
        {
            ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
            if (ReferenceEquals(_thumbnailItemTemplate, value))
            {
                return;
            }

            _gallery.Viewport.InvalidatePublicationScrollRestore();
            _thumbnailItemTemplate = value;
            if (_gallery.ViewMode == BrowserViewMode.Thumbnails)
            {
                _gallery.ItemsView.ItemTemplate = value ?? TileTemplate;
            }
        }
    }

    /// <summary>Provides an application's column schema while reusing the gallery's native table and lifecycle.</summary>
    /// <remarks>
    ///     The List template receives the same tile objects used by the thumbnail layout. Null uses the shared two-line
    ///     list row.
    /// </remarks>
    internal DataTemplate? ItemTemplate
    {
        get => _listItemTemplate;
        set
        {
            ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
            if (ReferenceEquals(_listItemTemplate, value))
            {
                return;
            }

            _gallery.Viewport.InvalidatePublicationScrollRestore();
            _listItemTemplate = value;
            if (_gallery.ViewMode == BrowserViewMode.List)
            {
                _gallery.ItemsView.ItemTemplate = value ?? (DataTemplate)_gallery.Resources["ListTemplate"];
            }
        }
    }

    /// <summary>The retained column header displayed only in List mode.</summary>
    /// <remarks>
    ///     The caller owns column definitions and commands; the shared table behavior supplies resizing, sorting and
    ///     copying.
    /// </remarks>
    internal UIElement? Header
    {
        get => _listHeader;
        set
        {
            ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
            if (ReferenceEquals(_listHeader, value))
            {
                return;
            }

            _gallery.Viewport.InvalidatePublicationScrollRestore();
            if (_tableHeader is { } previous)
            {
                Detach(previous);
            }

            _gallery.HeaderHost.Content = value;
            _listHeader = value;
            UpdateListHeaderVisibility();
        }
    }

    /// <summary>Whether a table shows its column headings.</summary>
    internal bool ShowsHeader
    {
        get => _showsHeader;
        set
        {
            _showsHeader = value;
            UpdateListHeaderVisibility();
        }
    }

    /// <summary>Shows the existing header only when the selected presentation uses its column schema.</summary>
    private void UpdateListHeaderVisibility()
    {
        var host = _gallery.HeaderHost;
        host.Visibility = _gallery.ViewMode == BrowserViewMode.List && _listHeader is not null ? Visibility.Visible : Visibility.Collapsed;
        // The rows take their widths from the headings, so hidden headings are still laid out, without height.
        host.MaxHeight = _showsHeader ? double.PositiveInfinity : 0;
        host.Opacity = _showsHeader ? 1 : 0;
        host.IsEnabled = _showsHeader;
    }

    /// <summary>Supplies finite column geometry without changing the caller's authored or resized column definitions.</summary>
    /// <param name="header">The exact schema header already owned by this gallery.</param>
    /// <param name="minimumWidth">The sum of fixed widths and minimum fluid widths, including column gaps.</param>
    /// <param name="leadingInset">A measured row's cell origin, or null to retain it while rows are unrealized.</param>
    /// <param name="trailingInset">Measured padding beyond the last cell, or null to retain the preceding geometry.</param>
    /// <returns>Whether the current mode uses this table geometry.</returns>
    internal bool UpdateTableLayout(Grid header, double minimumWidth, double? leadingInset, double? trailingInset)
    {
        if (_gallery.IsDisposed || !ReferenceEquals(header, _listHeader))
        {
            return false;
        }

        if (!ReferenceEquals(_tableHeader, header))
        {
            if (_tableHeader is { } previous)
            {
                previous.BringIntoViewRequested -= OnHeaderBringIntoViewRequested;
            }

            _tableHeader = header;
            header.BringIntoViewRequested += OnHeaderBringIntoViewRequested;
        }

        if (Math.Abs(_tableMinimumWidth - minimumWidth) > ThumbnailGalleryViewport.GeometryToleranceDips ||
            (leadingInset is { } nextLeading &&
             Math.Abs(nextLeading - _tableLeadingInset) > ThumbnailGalleryViewport.GeometryToleranceDips) ||
            (trailingInset is { } nextTrailing &&
             Math.Abs(nextTrailing - _tableTrailingInset) > ThumbnailGalleryViewport.GeometryToleranceDips))
        {
            _gallery.Viewport.InvalidatePublicationScrollRestore();
        }

        _tableMinimumWidth = minimumWidth;
        if (leadingInset is { } leading)
        {
            _tableLeadingInset = leading;
        }

        if (trailingInset is { } trailing)
        {
            _tableTrailingInset = trailing;
        }

        UpdateTableViewport();
        _gallery.Viewport.RestoreDetachedTable();

        return HasTableLayout;
    }

    /// <summary>Bounds horizontal table measurement while the existing GridView retains its finite vertical viewport.</summary>
    internal void UpdateTableViewport()
    {
        var table = HasTableLayout;
        // Arrange the translated header at its full schema width. A viewport-sized star slot would
        // layout-clip the host before its transform, hiding reachable columns as that clip scrolls left.
        _gallery.HeaderColumn.Width = table ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        ScrollViewer.SetHorizontalScrollMode(_gallery.ItemsView, table ? ScrollMode.Enabled : ScrollMode.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(_gallery.ItemsView,
            table ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        if (!table || _tableHeader is not { } header)
        {
            _gallery.HeaderHost.Width = double.NaN;
            _gallery.HeaderHost.HorizontalAlignment = HorizontalAlignment.Stretch;
            _gallery.HeaderViewport.Clip = null;
            _gallery.HeaderTranslation.X = 0;
            _tableExtentWidth = 0;
            if (_gallery.ItemsView.ItemsPanelRoot is ItemsStackPanel oldPanel)
            {
                oldPanel.MinWidth = 0;
            }

            return;
        }

        var viewport = _gallery.Viewport.Scroll is { ViewportWidth: > 0 } scroll ? scroll.ViewportWidth : _gallery.ItemsView.ActualWidth;
        var cells = Math.Max(_tableMinimumWidth, viewport - _tableLeadingInset - _tableTrailingInset);
        _tableExtentWidth = cells + _tableLeadingInset + _tableTrailingInset;
        _gallery.HeaderHost.HorizontalAlignment = HorizontalAlignment.Left;
        _gallery.HeaderHost.Width = cells + header.Padding.Left + header.Padding.Right +
                               header.Margin.Left + header.Margin.Right;
        _headerClip.Rect = new Rect(0, 0, Math.Max(0, Math.Min(_gallery.HeaderViewport.ActualWidth, viewport)),
            Math.Max(0, _gallery.HeaderViewport.ActualHeight));
        _gallery.HeaderViewport.Clip = _headerClip;
        if (_gallery.ItemsView.ItemsPanelRoot is ItemsStackPanel panel)
        {
            panel.MinWidth = Math.Max(0, _tableExtentWidth - _gallery.ItemsView.Padding.Left - _gallery.ItemsView.Padding.Right);
        }

        UpdateHeaderTranslation();
    }

    /// <summary>Aligns the first schema cell despite caller header and row padding differences.</summary>
    internal void UpdateHeaderTranslation()
    {
        if (HasTableLayout && _tableHeader is { } header)
        {
            _gallery.HeaderTranslation.X = _tableLeadingInset - header.Padding.Left - header.Margin.Left -
                                      _gallery.Viewport.HorizontalOffset;
        }
    }

    /// <summary>Forwards keyboard focus on an offscreen header or splitter to the native horizontal scroll owner.</summary>
    private void OnHeaderBringIntoViewRequested(UIElement sender, BringIntoViewRequestedEventArgs args)
    {
        if (!HasTableLayout || _gallery.Viewport.Scroll is not { } scroll)
        {
            return;
        }

        var target = args.TargetElement.TransformToVisual(_gallery.HeaderViewport).TransformBounds(args.TargetRect);
        var delta = target.Left < 0 ? target.Left : Math.Max(0, target.Right - scroll.ViewportWidth);
        if (delta != 0)
        {
            scroll.ChangeView(Math.Clamp(scroll.HorizontalOffset + delta, 0, scroll.ScrollableWidth), null, null, true);
            args.Handled = true;
        }
    }
}
