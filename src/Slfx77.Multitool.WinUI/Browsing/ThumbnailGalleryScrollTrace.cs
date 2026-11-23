using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Owns bounded, passive diagnostic event observations for one gallery.</summary>
internal sealed class ThumbnailGalleryScrollTrace
{
    private readonly ThumbnailGallery _gallery;
    private readonly ThumbnailGalleryViewport _viewport;

    internal ThumbnailGalleryScrollTrace(ThumbnailGallery gallery, ThumbnailGalleryViewport viewport)
    {
        _gallery = gallery;
        _viewport = viewport;
    }

    private const int MaximumScrollTraceRecords = 256;
    private static readonly bool ScrollTraceEnabled = ReadScrollTraceEnabled();
    private static int _scrollTraceRecords;
    private long _traceCapturedScrollRevision = -1;

    /// <summary>Reads the explicit diagnostic opt-in without allowing environment failures to affect controls.</summary>
    /// <returns>Whether this process requested bounded native gallery observations.</returns>
    private static bool ReadScrollTraceEnabled()
    {
        try
        {
            return Environment.GetEnvironmentVariable("MULTITOOL_GALLERY_SCROLL_TRACE") == "1";
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Pairs passive event observations without letting diagnostic interop failures affect the gallery.</summary>
    /// <param name="attach">Whether construction is attaching or disposal is detaching the same handlers.</param>
    internal void Configure(bool attach)
    {
        if (!ScrollTraceEnabled)
        {
            return;
        }

        try
        {
            if (attach)
            {
                _gallery.ItemsView.BringIntoViewRequested += OnScrollTraceBringIntoView;
                _gallery.ItemsView.SelectionChanged += OnScrollTraceSelectionChanged;
            }
            else
            {
                _gallery.ItemsView.BringIntoViewRequested -= OnScrollTraceBringIntoView;
                _gallery.ItemsView.SelectionChanged -= OnScrollTraceSelectionChanged;
            }
        }
        catch
        {
            Interlocked.Exchange(ref _scrollTraceRecords, MaximumScrollTraceRecords);
        }
    }

    /// <summary>Observes a native bring request without handling it, changing focus or requesting scrolling.</summary>
    /// <param name="sender">The existing gallery on the event route.</param>
    /// <param name="args">The native request, whose targets remain opaque diagnostic identities.</param>
    private void OnScrollTraceBringIntoView(UIElement sender, BringIntoViewRequestedEventArgs args)
    {
        Write("native-bring-into-view", nativeEvent: args);
    }

    /// <summary>Observes native selection independently of the optional shared preview-focus controller.</summary>
    /// <param name="sender">The retained native gallery.</param>
    /// <param name="args">The native selection notification.</param>
    private void OnScrollTraceSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        Write("native-selection-changed");
    }

    /// <summary>Writes at most 256 invariant metadata-only observations across all galleries in this process.</summary>
    /// <param name="stage">A fixed authored diagnostic stage, never source text.</param>
    /// <param name="scroll">An already known native scroll host; no visual traversal is performed.</param>
    /// <param name="capturedRevision">The publication revision when entering a preservation scope.</param>
    /// <param name="requested">The captured or requested vertical and horizontal offsets, when applicable.</param>
    /// <param name="restore">The exact clamped arguments and result of the existing native ChangeView call.</param>
    /// <param name="reason">A compiled caller name identifying an existing invalidation or restore request.</param>
    /// <param name="nativeEvent">The existing view, bring or collection event, read only through private type checks.</param>
    /// <remarks>
    ///     MULTITOOL_GALLERY_SCROLL_TRACE=1 opts in before process startup. Records contain no asset names,
    ///     file paths, text, source objects or navigation targets. Object hashes distinguish process-local
    ///     presentation objects only. No layout, focus, selection or scroll command is issued by diagnostics.
    ///     Missing observations remain unknown; stderr failure disables remaining records and never masks
    ///     application failures. This diagnostic does not establish the cause or repair of a scroll defect.
    /// </remarks>
    internal void Write(string stage, ScrollViewer? scroll = null, long? capturedRevision = null,
        (double? Vertical, double? Horizontal)? requested = null,
        (double Vertical, double Horizontal, bool Applied)? restore = null, string reason = "",
        object? nativeEvent = null)
    {
        if (!ScrollTraceEnabled || Volatile.Read(ref _scrollTraceRecords) >= MaximumScrollTraceRecords)
        {
            return;
        }

        var sequence = Interlocked.Increment(ref _scrollTraceRecords);
        if (sequence > MaximumScrollTraceRecords)
        {
            return;
        }

        try
        {
            if (capturedRevision is { } revision)
            {
                _traceCapturedScrollRevision = revision;
            }

            scroll ??= _viewport.Scroll;
            var selected = _gallery.ItemsView.SelectedItem;
            var viewChanged = nativeEvent as ScrollViewerViewChangedEventArgs;
            var bringIntoView = nativeEvent as BringIntoViewRequestedEventArgs;
            var collectionAction =
                nativeEvent is NotifyCollectionChangedEventArgs collection ? (int)collection.Action : -1;
            var target = bringIntoView?.TargetElement;
            var rect = bringIntoView?.TargetRect;
            var applied = restore is null ? -1 : Convert.ToInt32(restore.Value.Applied);
            var intermediate = viewChanged is null ? -1 : Convert.ToInt32(viewChanged.IsIntermediate);
            var bringHandled = bringIntoView is null ? -1 : Convert.ToInt32(bringIntoView.Handled);
            Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"[GalleryScroll] sequence={sequence}; tick={Stopwatch.GetTimestamp()}; gallery={RuntimeHelpers.GetHashCode(_gallery)}; stage={stage}; " +
                $"reason={reason}; {_viewport.DescribeTraceState(scroll, _traceCapturedScrollRevision)}; " +
                $"requestedVertical={requested?.Vertical ?? double.NaN:R}; requestedHorizontal={requested?.Horizontal ?? double.NaN:R}; " +
                $"clampedVertical={restore?.Vertical ?? double.NaN:R}; clampedHorizontal={restore?.Horizontal ?? double.NaN:R}; " +
                $"changeViewResult={applied}; intermediate={intermediate}; selectedIndex={_gallery.ItemsView.SelectedIndex}; " +
                $"selected={(selected is null ? 0 : RuntimeHelpers.GetHashCode(selected))}; collectionAction={collectionAction}; " +
                $"bringTarget={(target is null ? 0 : RuntimeHelpers.GetHashCode(target))}; bringHandled={bringHandled}; " +
                $"bringX={rect?.X ?? double.NaN:R}; bringY={rect?.Y ?? double.NaN:R}; bringWidth={rect?.Width ?? double.NaN:R}; " +
                $"bringHeight={rect?.Height ?? double.NaN:R}"));
        }
        catch
        {
            Interlocked.Exchange(ref _scrollTraceRecords, MaximumScrollTraceRecords);
        }
    }
}
