using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Owns mode-specific offsets, native scroll subscriptions and revision-qualified restoration.</summary>
internal sealed class ThumbnailGalleryViewport
{
    internal const double GeometryToleranceDips = 0.001;
    private readonly ThumbnailGallery _gallery;
    private readonly (double Width, double Height)?[] _modeViewports = new (double Width, double Height)?[2];
    private readonly double[] _verticalOffsets = new double[2];
    private double _listHorizontalOffset;
    private double? _pendingHorizontalOffset;
    private double? _pendingOffset;
    private bool _pendingPublicationRestore;
    private (double Width, double Height)? _pendingRestoreViewport;
    private bool _publishingPreservedView;
    private bool _restoreTableOffsets;
    private long _scrollRestoreRevision;
    private ScrollViewer? _scrollViewer;
    private BrowserViewMode _viewMode = BrowserViewMode.Thumbnails;

    internal ThumbnailGalleryViewport(ThumbnailGallery gallery)
    {
        _gallery = gallery;
        Trace = new ThumbnailGalleryScrollTrace(gallery, this);
    }

    internal ThumbnailGalleryScrollTrace Trace { get; }
    internal ScrollViewer? Scroll => _scrollViewer;
    internal double HorizontalOffset => _scrollViewer?.HorizontalOffset ?? 0;
    internal BrowserViewMode Mode => _viewMode;
    internal bool IsPublishing => _publishingPreservedView;

    internal void AttachInput()
    {
        _gallery.ItemsView.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnViewPointerNavigation), true);
        _gallery.ItemsView.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnViewPointerNavigation), true);
        _gallery.ItemsView.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnViewKeyNavigation), true);
        Trace.Configure(true);
    }

    internal void DetachInput()
    {
        _gallery.ItemsView.RemoveHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnViewPointerNavigation));
        _gallery.ItemsView.RemoveHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnViewPointerNavigation));
        _gallery.ItemsView.RemoveHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnViewKeyNavigation));
        Trace.Configure(false);
    }

    internal void RememberDetachedTable()
    {
        var scroll = _scrollViewer ?? FindScrollViewer(_gallery.ItemsView);
        _verticalOffsets[(int)BrowserViewMode.List] = _pendingOffset ?? scroll?.VerticalOffset ?? 0;
        _listHorizontalOffset = _pendingHorizontalOffset ?? scroll?.HorizontalOffset ?? 0;
        RememberScrollViewport(scroll);
        _restoreTableOffsets = true;
        CancelScrollRestore();
    }

    internal void RestoreDetachedTable()
    {
        if (_restoreTableOffsets)
        {
            _restoreTableOffsets = false;
            if (_gallery.Table.HasTableLayout)
            {
                RestoreScrollAfterLayout(_verticalOffsets[(int)BrowserViewMode.List], _listHorizontalOffset);
            }
        }
    }

    internal void ChangeMode(BrowserViewMode value)
    {
        ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
        if (value is not (BrowserViewMode.List or BrowserViewMode.Thumbnails))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        if (_viewMode == value)
        {
            return;
        }

        var scroll = FindScrollViewer(_gallery.ItemsView);
        _verticalOffsets[(int)_viewMode] = _pendingOffset ??
                                           (_restoreTableOffsets && _viewMode == BrowserViewMode.List
                                               ? _verticalOffsets[(int)_viewMode]
                                               : scroll?.VerticalOffset ?? 0);
        if (_viewMode == BrowserViewMode.List)
        {
            _listHorizontalOffset = _pendingHorizontalOffset ??
                                    (_restoreTableOffsets ? _listHorizontalOffset : scroll?.HorizontalOffset ?? 0);
        }

        RememberScrollViewport(scroll);
        CancelScrollRestore();
        _gallery.Realization.ReleaseRealizedTiles();
        _viewMode = value;
        _gallery.Table.ApplyMode(value);
        RestoreScrollAfterLayout(_verticalOffsets[(int)value],
            value == BrowserViewMode.List ? _listHorizontalOffset : 0);
        _gallery.RaiseViewModeChanged();
        _gallery.QueuePreviewFocusRestore();
    }

    internal string DescribeTraceState(ScrollViewer? scroll, long capturedRevision)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"mode={(int)_viewMode}; revision={_scrollRestoreRevision}; capturedRevision={capturedRevision}; publishing={_publishingPreservedView}; " +
            $"publicationPending={_pendingPublicationRestore}; loaded={_gallery.ItemsView.IsLoaded}; disposed={_gallery.IsDisposed}; " +
            $"scroll={(scroll is null ? 0 : RuntimeHelpers.GetHashCode(scroll))}; vertical={scroll?.VerticalOffset ?? double.NaN:R}; " +
            $"horizontal={scroll?.HorizontalOffset ?? double.NaN:R}; extentHeight={scroll?.ExtentHeight ?? double.NaN:R}; " +
            $"viewportHeight={scroll?.ViewportHeight ?? double.NaN:R}; scrollableHeight={scroll?.ScrollableHeight ?? double.NaN:R}; " +
            $"extentWidth={scroll?.ExtentWidth ?? double.NaN:R}; viewportWidth={scroll?.ViewportWidth ?? double.NaN:R}; " +
            $"scrollableWidth={scroll?.ScrollableWidth ?? double.NaN:R}; pendingVertical={_pendingOffset ?? double.NaN:R}; " +
            $"pendingHorizontal={_pendingHorizontalOffset ?? double.NaN:R}; " +
            $"publicationViewportWidth={_pendingRestoreViewport?.Width ?? double.NaN:R}; " +
            $"publicationViewportHeight={_pendingRestoreViewport?.Height ?? double.NaN:R}; " +
            $"storedListVertical={_verticalOffsets[(int)BrowserViewMode.List]:R}; " +
            $"storedThumbnailVertical={_verticalOffsets[(int)BrowserViewMode.Thumbnails]:R}; storedListHorizontal={_listHorizontalOffset:R}");
    }

    /// <summary>Subscribes once to the current native template's viewport and offset notifications.</summary>
    internal void ObserveScrollViewer()
    {
        var scroll = FindScrollViewer(_gallery.ItemsView);
        if (ReferenceEquals(scroll, _scrollViewer))
        {
            return;
        }

        DetachScrollViewer();
        _scrollViewer = scroll;
        if (scroll is not null)
        {
            scroll.ViewChanged += OnNativeViewChanged;
            scroll.SizeChanged += OnNativeViewportSizeChanged;
        }
    }

    /// <summary>Releases borrowed template subscriptions without changing either native scroll offset.</summary>
    internal void DetachScrollViewer()
    {
        if (_scrollViewer is not { } scroll)
        {
            return;
        }

        scroll.ViewChanged -= OnNativeViewChanged;
        scroll.SizeChanged -= OnNativeViewportSizeChanged;
        _scrollViewer = null;
    }

    /// <summary>Keeps the clipped header on the same horizontal coordinate as the native rows.</summary>
    private void OnNativeViewChanged(object? sender, ScrollViewerViewChangedEventArgs args)
    {
        if (!_gallery.IsDisposed && ReferenceEquals(sender, _scrollViewer))
        {
            Trace.Write("native-view-changed", _scrollViewer, nativeEvent: args);
            _gallery.Table.UpdateHeaderTranslation();
        }
    }

    /// <summary>Recalculates the finite table extent when the native viewport changes size.</summary>
    private void OnNativeViewportSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (!_gallery.IsDisposed && ReferenceEquals(sender, _scrollViewer))
        {
            _gallery.Table.UpdateTableViewport();
        }
    }

    /// <summary>Publishes immutable item replacements and selection rebinding without moving the current viewport.</summary>
    /// <exception cref="ArgumentNullException">The publication is null.</exception>
    /// <exception cref="InvalidOperationException">Another preserved publication is running.</exception>
    /// <exception cref="ObjectDisposedException">The gallery is retired.</exception>
    internal void PublishPreservingView(Action publication)
    {
        ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
        ArgumentNullException.ThrowIfNull(publication);
        if (_publishingPreservedView)
        {
            throw new InvalidOperationException("A preserved gallery publication is already running.");
        }

        var scroll = _gallery.ItemsView.IsLoaded ? FindScrollViewer(_gallery.ItemsView) : null;
        var revision = _scrollRestoreRevision;
        var mode = _viewMode;
        var hadPendingRestore = _pendingOffset is not null;
        var publicationOwnsRestore = !hadPendingRestore || _pendingPublicationRestore;
        var offset = _pendingOffset ?? scroll?.VerticalOffset;
        var horizontal = _pendingHorizontalOffset ?? scroll?.HorizontalOffset ?? 0;
        // A pending mode/reset target keeps its own geometry and cancellation authority through publication.
        var viewport = _pendingRestoreViewport;
        if (!hadPendingRestore)
        {
            viewport = scroll is null ? null : (scroll.ViewportWidth, scroll.ViewportHeight);
        }

        Trace.Write("scope-enter", scroll, revision, (offset, horizontal));
        var completed = false;
        _publishingPreservedView = true;
        try
        {
            publication();
            completed = true;
        }
        finally
        {
            _publishingPreservedView = false;
            try
            {
                Trace.Write("scope-exit", scroll, requested: (offset, horizontal));
                if (!_gallery.IsDisposed && _gallery.ItemsView.IsLoaded && offset is { } vertical && mode == _viewMode &&
                    revision == _scrollRestoreRevision && ReferenceEquals(scroll, FindScrollViewer(_gallery.ItemsView)))
                {
                    RestoreScrollAfterLayout(vertical, horizontal);
                    _pendingPublicationRestore = publicationOwnsRestore;
                    _pendingRestoreViewport = viewport;
                }
                else
                {
                    Trace.Write("scope-abandoned", scroll);
                }
            }
            catch when (!completed)
            {
                /* Preserve the original publication exception. */
            }
        }
    }

    /// <summary>Invalidates only publication-owned scroll work while retaining an intentional reset or mode request.</summary>
    /// <param name="reason">The compiled caller name, used only by opt-in observations.</param>
    internal void InvalidatePublicationScrollRestore(
        [CallerMemberName] string reason = "")
    {
        Trace.Write("structural-invalidation", reason: reason);
        _scrollRestoreRevision++;
        Array.Clear(_modeViewports);
        _pendingRestoreViewport = null;
        if (_pendingPublicationRestore)
        {
            CancelScrollRestore(reason);
        }
    }

    /// <summary>Lets an explicit pointer gesture supersede a queued viewport restoration.</summary>
    /// <param name="sender">The native gallery receiving the routed gesture.</param>
    /// <param name="args">The pointer or wheel gesture, including a handled child gesture.</param>
    private void OnViewPointerNavigation(object sender, PointerRoutedEventArgs args)
    {
        CancelScrollRestore();
    }

    /// <summary>Lets keyboard navigation supersede a queued viewport restoration, including handled child keys.</summary>
    /// <param name="sender">The native gallery receiving the routed key.</param>
    /// <param name="args">The key that supersedes pending viewport restoration.</param>
    private void OnViewKeyNavigation(object sender, KeyRoutedEventArgs args)
    {
        CancelScrollRestore();
    }

    /// <summary>Starts new source or filter results at the beginning in both layouts.</summary>
    internal void ResetScrollPositions()
    {
        ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
        Array.Clear(_verticalOffsets);
        Array.Clear(_modeViewports);
        _listHorizontalOffset = 0;
        RestoreScrollAfterLayout(0, 0);
    }

    /// <summary>Remembers the outgoing mode's own viewport without replacing an unapplied target with provisional geometry.</summary>
    /// <param name="scroll">The existing native item scroller, if it has been created.</param>
    private void RememberScrollViewport(ScrollViewer? scroll)
    {
        if (_pendingOffset is not null)
        {
            _modeViewports[(int)_viewMode] = _pendingRestoreViewport;
        }
        else if (!_restoreTableOffsets || _viewMode != BrowserViewMode.List)
        {
            _modeViewports[(int)_viewMode] = scroll is null ? null : (scroll.ViewportWidth, scroll.ViewportHeight);
        }
    }

    /// <summary>Waits for native layout before restoring an offset; no forced layout or render tick is used.</summary>
    /// <param name="offset">The vertical position retained independently for the current presentation.</param>
    /// <param name="horizontalOffset">The List table's horizontal position, or zero for Thumbnails.</param>
    /// <param name="reason">The compiled caller name, used only by opt-in observations.</param>
    private void RestoreScrollAfterLayout(double offset, double horizontalOffset,
        [CallerMemberName] string reason = "")
    {
        CancelScrollRestore(reason);
        _pendingOffset = offset;
        _pendingHorizontalOffset = horizontalOffset;
        _pendingRestoreViewport = _modeViewports[(int)_viewMode];
        Trace.Write("restore-queued", requested: (offset, horizontalOffset), reason: reason);
        _gallery.ItemsView.LayoutUpdated += OnLayoutUpdated;
    }

    /// <summary>Applies the pending offset only to the current layout and then detaches its one-shot observer.</summary>
    private void OnLayoutUpdated(object? sender, object args)
    {
        if (_gallery.IsDisposed || _pendingOffset is not { } offset)
        {
            CancelScrollRestore();
            return;
        }

        if ((_viewMode == BrowserViewMode.List && _gallery.ItemsView.ItemsPanelRoot is not ItemsStackPanel) ||
            (_viewMode == BrowserViewMode.Thumbnails && _gallery.ItemsView.ItemsPanelRoot is not ItemsWrapGrid))
        {
            return;
        }

        if (!_gallery.ItemsView.IsLoaded || _gallery.ItemsView.ActualHeight <= 0 || FindScrollViewer(_gallery.ItemsView) is not { } scroll)
        {
            return;
        }

        ObserveScrollViewer();
        _gallery.Table.UpdateTableViewport();
        if (_gallery.Table.HasTableLayout && scroll.ExtentWidth + 1 < _gallery.Table.ExtentWidth)
        {
            return;
        }

        var horizontal = _viewMode == BrowserViewMode.List ? _pendingHorizontalOffset ?? 0 : 0;
        // Virtualized replacement or a mode return can temporarily underestimate extent despite unchanged row geometry.
        // A 0.001-DIP tolerance ignores viewport and extent floating-point noise; real resizing permits clamping.
        if (_pendingRestoreViewport is { } viewport &&
            Math.Abs(scroll.ViewportWidth - viewport.Width) <= GeometryToleranceDips &&
            Math.Abs(scroll.ViewportHeight - viewport.Height) <= GeometryToleranceDips &&
            (offset > scroll.ScrollableHeight + GeometryToleranceDips ||
             horizontal > scroll.ScrollableWidth + GeometryToleranceDips))
        {
            Trace.Write("restore-waits-for-extent", scroll, requested: (offset, horizontal));
            return;
        }

        Trace.Write("restore-ready", scroll, requested: (offset, horizontal));
        CancelScrollRestore();
        var clampedHorizontal = Math.Min(horizontal, scroll.ScrollableWidth);
        var clampedVertical = Math.Min(offset, scroll.ScrollableHeight);
        var changed = scroll.ChangeView(clampedHorizontal, clampedVertical, null, true);
        Trace.Write("restore-change-view", scroll, requested: (offset, horizontal),
            restore: (clampedVertical, clampedHorizontal, changed));
    }

    /// <summary>Invalidates pending work on source replacement, another mode change or disposal.</summary>
    /// <param name="reason">The compiled caller name, used only by opt-in observations.</param>
    internal void CancelScrollRestore([CallerMemberName] string reason = "")
    {
        Trace.Write("restore-invalidated", reason: reason);
        _scrollRestoreRevision++;
        _gallery.ItemsView.LayoutUpdated -= OnLayoutUpdated;
        _pendingOffset = null;
        _pendingHorizontalOffset = null;
        _pendingPublicationRestore = false;
        _pendingRestoreViewport = null;
    }

    /// <summary>Finds only the native item view's scroll host without descending into realized item templates.</summary>
    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer scroll)
        {
            return scroll;
        }

        if (root is ItemsPresenter)
        {
            return null;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (FindScrollViewer(VisualTreeHelper.GetChild(root, index)) is { } child)
            {
                return child;
            }
        }

        return null;
    }
}
