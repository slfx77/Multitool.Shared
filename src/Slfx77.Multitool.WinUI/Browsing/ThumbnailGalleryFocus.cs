using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Owns exact-reference preview selection and revision-qualified native restoration.</summary>
internal sealed class ThumbnailGalleryFocus : IDisposable
{
    private readonly ThumbnailGallery _gallery;
    private long _previewFocusRevision;
    private bool _previewFocusUnmounted;
    private Predicate<ThumbnailTile>? _previewItemCurrent;
    private Func<bool>? _previewSelectionSuppressed;
    private long? _queuedPreviewFocusRevision;
    private bool _restoringPreviewFocus;

    internal ThumbnailGalleryFocus(ThumbnailGallery gallery) => _gallery = gallery;

    internal ThumbnailTile? FocusedItem { get; private set; }

    internal void Mount() => _previewFocusUnmounted = false;

    internal void Unmount()
    {
        _previewFocusUnmounted = true;
        InvalidatePreviewFocusRestore();
    }

    public void Dispose()
    {
        InvalidatePreviewFocusRestore();
        _gallery.ItemsView.SelectionChanged -= OnPreviewSelectionChanged;
        FocusedItem = null;
        _previewSelectionSuppressed = null;
        _previewItemCurrent = null;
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
    internal void ConfigurePreviewFocus(Func<bool> isSelectionSuppressed, Predicate<ThumbnailTile> isCurrentItem)
    {
        ObjectDisposedException.ThrowIf(_gallery.IsDisposed, _gallery);
        ArgumentNullException.ThrowIfNull(isSelectionSuppressed);
        ArgumentNullException.ThrowIfNull(isCurrentItem);
        var alreadyConfigured = _previewSelectionSuppressed is not null;
        InvalidatePreviewFocusRestore();
        _previewSelectionSuppressed = isSelectionSuppressed;
        _previewItemCurrent = isCurrentItem;
        if (!alreadyConfigured)
        {
            _gallery.ItemsView.SelectionChanged += OnPreviewSelectionChanged;
        }
    }

    /// <summary>Drops preview focus and native selection on explicit source replacement without requesting a preview.</summary>
    /// <remarks>
    ///     Call on the owning UI thread before releasing old adapter items. This does not change export checks,
    ///     playback or scrolling. A retired gallery is already clear, so repeated post-disposal calls are harmless.
    /// </remarks>
    internal void ClearPreviewFocus()
    {
        if (_gallery.IsDisposed)
        {
            return;
        }

        InvalidatePreviewFocusRestore();
        FocusedItem = null;
        var previousRestore = _restoringPreviewFocus;
        _restoringPreviewFocus = true;
        try
        {
            _gallery.ItemsView.SelectedItem = null;
        }
        finally
        {
            _restoringPreviewFocus = previousRestore;
        }
    }

    /// <summary>Restores a retained current occurrence synchronously without requesting another preview.</summary>
    /// <returns>Whether the still-current exact retained item is selected in the native projection.</returns>
    /// <remarks>
    ///     Call on the owning UI thread before an explicit reveal requests scrolling or keyboard focus.
    ///     This bypasses transient selection-suppression and mount checks, but still requires current-source admission,
    ///     exact native item membership and unchanged focus authority. It does not explicitly scroll or focus the view.
    ///     Hidden items, cleared focus and retired sources return false without changing retained focus.
    /// </remarks>
    internal bool RestorePreviewFocus()
    {
        if (_gallery.IsDisposed || FocusedItem is not { } focused)
        {
            return false;
        }

        return RestorePreviewFocus(_previewFocusRevision, focused, false);
    }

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
    internal bool RebindPreviewFocus(ThumbnailTile previous, ThumbnailTile replacement)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(replacement);
        if (_gallery.IsDisposed || _previewItemCurrent is not { } current || !ReferenceEquals(FocusedItem, previous))
        {
            return false;
        }

        var revision = _previewFocusRevision;
        if (!current(replacement) || _gallery.IsDisposed || revision != _previewFocusRevision ||
            !ReferenceEquals(FocusedItem, previous))
        {
            return false;
        }

        InvalidatePreviewFocusRestore();
        FocusedItem = replacement;
        QueuePreviewFocusRestore();
        return true;
    }

    /// <summary>Coalesces native selection restoration after the current projection or layout finishes updating.</summary>
    /// <remarks>
    ///     The owning UI queue restores only a still-current, visible exact item reference. A newer selection,
    ///     clear, reconfiguration, unload or disposal invalidates the queued request. Restoration does not explicitly
    ///     move keyboard focus or request scrolling; native selection behavior is retained. No preview notification is
    ///     repeated. Unmounted galleries restore after their next load.
    /// </remarks>
    internal void QueuePreviewFocusRestore()
    {
        if (_gallery.IsDisposed || _previewFocusUnmounted || _previewSelectionSuppressed is null ||
            FocusedItem is not { } focused || _queuedPreviewFocusRevision == _previewFocusRevision)
        {
            return;
        }

        var revision = _previewFocusRevision;
        _queuedPreviewFocusRevision = revision;
        if (!_gallery.DispatcherQueue.TryEnqueue(() => RestorePreviewFocus(revision, focused, true)) &&
            _queuedPreviewFocusRevision == revision)
        {
            _queuedPreviewFocusRevision = null;
        }
    }

    /// <summary>Rejects transient native choices and commits one admitted exact-reference preview before notification.</summary>
    /// <param name="sender">The retained native item view.</param>
    /// <param name="args">The native selection notification, independent of export check changes.</param>
    private void OnPreviewSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_gallery.IsDisposed || _previewFocusUnmounted || _restoringPreviewFocus ||
            _previewSelectionSuppressed is not { } suppressed || _previewItemCurrent is not { } current ||
            _gallery.ItemsView.SelectedItem is not ThumbnailTile item || ReferenceEquals(item, FocusedItem))
        {
            return;
        }

        var revision = _previewFocusRevision;
        if (suppressed() || _gallery.IsDisposed || revision != _previewFocusRevision || !current(item) ||
            _gallery.IsDisposed || revision != _previewFocusRevision || !ReferenceEquals(_gallery.ItemsView.SelectedItem, item))
        {
            return;
        }

        InvalidatePreviewFocusRestore();
        FocusedItem = item;
        _gallery.RaisePreviewFocusChanged(item);
    }

    /// <summary>Restores only the queued item's still-current visible reference without dispatching another preview.</summary>
    /// <param name="revision">The source, configuration and focus revision captured before queue admission.</param>
    /// <param name="focused">The exact retained item captured for this restoration.</param>
    /// <param name="isQueued">Whether transient publication and unmounted views must defer restoration.</param>
    /// <returns>Whether the same still-current retained item is selected after native notification completes.</returns>
    private bool RestorePreviewFocus(long revision, ThumbnailTile focused, bool isQueued)
    {
        if (_queuedPreviewFocusRevision == revision)
        {
            _queuedPreviewFocusRevision = null;
        }

        if (_gallery.IsDisposed || revision != _previewFocusRevision || !ReferenceEquals(FocusedItem, focused) ||
            _previewSelectionSuppressed is not { } suppressed || _previewItemCurrent is not { } current ||
            (isQueued && (_previewFocusUnmounted || !_gallery.ItemsView.IsLoaded)))
        {
            return false;
        }

        if ((isQueued && suppressed()) || _gallery.IsDisposed || revision != _previewFocusRevision || !current(focused) ||
            _gallery.IsDisposed || revision != _previewFocusRevision || !ContainsNativePreviewItem(focused) ||
            !ReferenceEquals(FocusedItem, focused))
        {
            return false;
        }

        var previousRestore = _restoringPreviewFocus;
        _restoringPreviewFocus = true;
        try
        {
            _gallery.ItemsView.SelectedItem = focused;
        }
        finally
        {
            _restoringPreviewFocus = previousRestore;
        }

        return !_gallery.IsDisposed && revision == _previewFocusRevision && ReferenceEquals(FocusedItem, focused)
               && ReferenceEquals(_gallery.ItemsView.SelectedItem, focused);
    }

    /// <summary>Requires exact native item identity instead of comparing names or an item's overridden equality.</summary>
    /// <param name="focused">The retained source occurrence, which may currently be hidden.</param>
    /// <returns>Whether this exact object is present in the native projection.</returns>
    private bool ContainsNativePreviewItem(ThumbnailTile focused)
    {
        return TableSourceItems.ContainsReference(_gallery.ItemsView.Items, focused);
    }

    /// <summary>Invalidates pending restoration while leaving semantic focus to its explicit caller.</summary>
    private void InvalidatePreviewFocusRestore()
    {
        _previewFocusRevision++;
        _queuedPreviewFocusRevision = null;
    }
}
