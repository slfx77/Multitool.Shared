using System.ComponentModel;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks failed artwork, bounded negative caching and stale-result rejection through the actual native loader.</summary>
/// <remarks>An external harness must impose a process timeout and inspect the receipt; normal exit alone is not a pass.</remarks>
internal sealed class ThumbnailFailureProbe : Window, IAsyncDisposable
{
    private readonly string _receipt;
    private readonly ContentControl _root = new();
    private readonly TextBlock _state = new() { Text = "Running thumbnail failure probe." };
    private readonly ThumbnailGallery _gallery = new();
    private readonly GalleryThumbnailItem _item = new() { Reference = 1, DisplayName = "Failure and refresh fixture" };
    private readonly BrowserSession _browser = new();
    private readonly WindowLifetime _lifetime;
    private ThumbnailLoader<int>? _loader;
    private BrowserLease? _lease;
    private Exception? _decodeFailure;
    private TaskCompletionSource? _publication;
    private TaskCompletionSource? _heldEntered;
    private TaskCompletionSource? _heldRelease;
    private Task? _run;
    private bool _expectPixels;
    private bool _closing;
    private int _decodeCalls;
    private int _failurePublications;
    private int _heldObservedCancellation;
    private int _assertions;
    private int _failures;

    /// <summary>Creates a native fixture and exclusively reserves its requested JSON-lines evidence file.</summary>
    /// <param name="receipt">A new evidence file in an existing directory; existing files are never overwritten.</param>
    public ThumbnailFailureProbe(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        var layout = new Grid { Padding = new Thickness(24), RowSpacing = 12 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.Children.Add(_state);
        Grid.SetRow(_gallery, 1);
        layout.Children.Add(_gallery);
        _root.Content = layout;
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _root;
        Title = "Thumbnail failure probe";
        AutomationProperties.SetAutomationId(_state, "ThumbnailFailure.State");
        AutomationProperties.SetAutomationId(_gallery, "ThumbnailFailure.Gallery");
        AppWindow.Resize(new SizeInt32(640, 400));
        _gallery.ItemsView.ItemsSource = new[] { _item };
        _item.PropertyChanged += OnItemChanged;
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
    }

    /// <summary>Starts the opt-in assertions only after the controls have a native dispatcher and XAML root.</summary>
    /// <param name="sender">The mounted root.</param><param name="args">The first loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        if (_closing) return;
        Record("ready");
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Runs three expected-failure cases and two held-source cases, reporting actual native observations.</summary>
    /// <returns>Completion of assertions and error reporting before ordinary window closure.</returns>
    private async Task RunAsync()
    {
        try
        {
            await CheckExpectedFailureAsync("win32", new Win32Exception(2));
            await CheckExpectedFailureAsync("timeout", new TimeoutException("Synthetic media completion timeout."));
            await CheckExpectedFailureAsync("malformed", new InvalidDataException("Synthetic malformed image."));
            await CheckStaleFailureAsync(replaceSource: true);
            await CheckStaleFailureAsync(replaceSource: false);
            Record("complete", _failures == 0 && !_closing);
        }
        catch (Exception error)
        {
            ReportFailure(error);
        }
        finally
        {
            _heldRelease?.TrySetResult();
        }
    }

    /// <summary>Checks negative reuse and eviction, refresh retry, pressure trimming and final counters through actual native publications.</summary>
    /// <param name="label">Stable fixture identifier used in the receipt.</param>
    /// <param name="failure">The exact expected decoder error raised on the dedicated worker.</param>
    /// <returns>Completion after failed and successful publications, trimming and retirement of both source caches.</returns>
    private async Task CheckExpectedFailureAsync(string label, Exception failure)
    {
        _state.Text = "Checking " + label + " failure and refresh.";
        _decodeFailure = failure;
        Interlocked.Exchange(ref _decodeCalls, 0);
        await RefreshSourceAsync();
        var generation = _lease!.Snapshot.Generation;
        await RequestPublicationAsync(expectPixels: false);
        Check(label + "-failed-marker", _item.Thumbnail is null && _item.PlaceholderGlyph == "\uE783");
        Check(label + "-decoded-once", Volatile.Read(ref _decodeCalls) == 1);
        Check(label + "-negative-miss-accounting", _loader!.CacheStatistics == new CacheStatistics(1, 1, 0, 1, 0));

        _item.IsRealized = false;
        await RequestPublicationAsync(expectPixels: false);
        Check(label + "-negative-cache-on-realization", Volatile.Read(ref _decodeCalls) == 1);
        Check(label + "-negative-hit-accounting", _loader.CacheStatistics == new CacheStatistics(1, 1, 1, 1, 0));
        var negativeTrim = await Task.Run(() => _loader.TrimCacheToBytes(0));
        Check(label + "-negative-pressure-trim", negativeTrim == 1 &&
            _loader.CacheStatistics == new CacheStatistics(0, 0, 1, 1, 1));
        Check(label + "-trim-preserves-failure-visual", _item.IsRealized && _item.Thumbnail is null &&
            _item.PlaceholderGlyph == "\uE783" && Volatile.Read(ref _decodeCalls) == 1 &&
            !_lease.Snapshot.CancellationToken.IsCancellationRequested);
        await RequestPublicationAsync(expectPixels: false);
        Check(label + "-evicted-negative-retries", Volatile.Read(ref _decodeCalls) == 2 &&
            _loader.CacheStatistics == new CacheStatistics(1, 1, 1, 2, 1));

        _decodeFailure = null;
        var retiredLoader = _loader;
        await RefreshSourceAsync();
        Check(label + "-disposed-negative-counters-retained",
            retiredLoader.CacheStatistics == new CacheStatistics(0, 0, 1, 2, 2) && retiredLoader.TrimCacheToBytes(0) == 0);
        Check(label + "-new-source-generation", _lease!.Snapshot.Generation > generation);
        await RequestPublicationAsync(expectPixels: true);
        Check(label + "-refresh-retries", Volatile.Read(ref _decodeCalls) == 3);
        Check(label + "-refresh-publishes-pixels", _item.Thumbnail is not null &&
            _item.PlaceholderVisibility == Visibility.Collapsed && _item.PlaceholderGlyph != "\uE783");
        Check(label + "-positive-cache-accounting", _loader!.CacheStatistics == new CacheStatistics(1, 4, 0, 1, 0));
        var published = _item.Thumbnail;
        var positiveTrim = await Task.Run(() => _loader.TrimCacheToBytes(0));
        Check(label + "-positive-pressure-trim", positiveTrim == 4 &&
            _loader.CacheStatistics == new CacheStatistics(0, 0, 0, 1, 1));
        Check(label + "-trim-preserves-realized-bitmap", _item.IsRealized && ReferenceEquals(published, _item.Thumbnail) &&
            Volatile.Read(ref _decodeCalls) == 3 && !_lease.Snapshot.CancellationToken.IsCancellationRequested);
        await _loader.ClearSessionAsync();
        Check(label + "-clear-retains-counters", _loader.CacheStatistics == new CacheStatistics(0, 0, 0, 1, 1));
        await _loader.DisposeAsync();
        Check(label + "-dispose-retains-counters", _loader.CacheStatistics == new CacheStatistics(0, 0, 0, 1, 1) &&
            _loader.TrimCacheToBytes(0) == 0 && ReferenceEquals(published, _item.Thumbnail));
    }

    /// <summary>Retires a held failing decoder and verifies it cannot overwrite a replacement or publish after cancellation.</summary>
    /// <param name="replaceSource">Whether to publish a new source and successful thumbnail before releasing the old decoder.</param>
    /// <returns>Completion after the old worker drains, its lease releases and the dispatcher processes pending work.</returns>
    private async Task CheckStaleFailureAsync(bool replaceSource)
    {
        var label = replaceSource ? "replacement" : "cancellation";
        _state.Text = "Checking stale failure after " + label + ".";
        await RefreshSourceAsync();
        _heldEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _heldRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _heldObservedCancellation, 0);
        _loader!.BeginSession(DecodeHeld, _lease!.Snapshot.CancellationToken);
        _item.IsRealized = true;
        _loader.Request(_item);
        await _heldEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var oldLoader = _loader;
        var oldLease = _lease;
        try
        {
            if (replaceSource)
                await _browser.ReplaceAsync(new FolderAssetSource(Path.GetDirectoryName(_receipt)!));
            else
                await _browser.DisposeAsync();
            Check(label + "-source-token-canceled", oldLease.Snapshot.CancellationToken.IsCancellationRequested);
            var retirement = oldLoader.DisposeAsync().AsTask();
            Check(label + "-worker-retirement-pending", !retirement.IsCompleted);
            _loader = null;
            _lease = null;
            if (replaceSource)
            {
                _decodeFailure = null;
                MountCurrentSource();
                await RequestPublicationAsync(expectPixels: true);
            }
            var published = _item.Thumbnail;
            var failurePublications = _failurePublications;
            _heldRelease.TrySetResult();
            await retirement.WaitAsync(TimeSpan.FromSeconds(10));
            await oldLease.DisposeAsync();
            await DrainDispatcherAsync();
            Check(label + "-old-decoder-observed-cancellation", Volatile.Read(ref _heldObservedCancellation) == 1);
            Check(label + "-no-stale-failure-marker", _failurePublications == failurePublications);
            Check(label + "-retains-current-visual", ReferenceEquals(published, _item.Thumbnail) &&
                (replaceSource ? _item.Thumbnail is not null : _item.Thumbnail is null));
            Check(label + "-retired-cache-has-no-stale-negative",
                oldLoader.CacheStatistics == new CacheStatistics(0, 0, 0, 1, 0) && oldLoader.TrimCacheToBytes(0) == 0);
            if (replaceSource)
                Check(label + "-current-cache-unaffected", _loader!.CacheStatistics == new CacheStatistics(1, 4, 0, 1, 0));
        }
        finally
        {
            _heldRelease.TrySetResult();
            await oldLoader.DisposeAsync();
            await oldLease.DisposeAsync();
        }
    }

    /// <summary>Drains the current loader before transferring a newly opened folder into the browser session.</summary>
    /// <returns>Completion after the source generation and its independent thumbnail cache are replaced.</returns>
    private async Task RefreshSourceAsync()
    {
        await RetireCurrentLoaderAsync();
        await _browser.ReplaceAsync(new FolderAssetSource(Path.GetDirectoryName(_receipt)!));
        MountCurrentSource();
    }

    /// <summary>Retains the current source and starts the actual loader with its retirement token.</summary>
    private void MountCurrentSource()
    {
        _lease = _browser.AcquireCurrent() ?? throw new InvalidOperationException("The probe source was not published.");
        _loader = new ThumbnailLoader<int>(DispatcherQueue, 96, 1, 2, 4);
        _loader.BeginSession(DecodeConfigured, _lease.Snapshot.CancellationToken);
    }

    /// <summary>Raises the configured expected error or returns one independently owned pixel on the actual worker.</summary>
    /// <param name="reference">The fixture's stable occurrence.</param><param name="cellPixels">Requested loader bound.</param>
    /// <param name="token">The current source's worker token.</param><returns>One opaque red pixel when no error is configured.</returns>
    private DecodedImage DecodeConfigured(int reference, int cellPixels, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _decodeCalls);
        if (_decodeFailure is { } failure) throw failure;
        return new DecodedImage(1, 1, new byte[] { 255, 0, 0, 255 });
    }

    /// <summary>Waits only on a fixture gate, then deliberately raises a process timeout after source cancellation.</summary>
    /// <param name="reference">The held fixture occurrence.</param><param name="cellPixels">Requested loader bound.</param>
    /// <param name="token">The old source's cancellation token.</param><returns>No pixels; this fixture always throws.</returns>
    /// <exception cref="TimeoutException">The expected stale process failure, or failure of the fixture's own release deadline.</exception>
    private DecodedImage? DecodeHeld(int reference, int cellPixels, CancellationToken token)
    {
        _heldEntered!.TrySetResult();
        if (!_heldRelease!.Task.Wait(TimeSpan.FromSeconds(15)))
            throw new TimeoutException("The held failure decoder exceeded its fixture deadline.");
        if (token.IsCancellationRequested) Interlocked.Exchange(ref _heldObservedCancellation, 1);
        throw new TimeoutException("Synthetic process failure after source retirement.");
    }

    /// <summary>Requests a realized tile and waits for its actual native publication notification.</summary>
    /// <param name="expectPixels">True for a successful image; false for the existing failed-artwork glyph.</param>
    /// <returns>Completion of the expected publication, or a bounded fixture failure.</returns>
    private async Task RequestPublicationAsync(bool expectPixels)
    {
        _expectPixels = expectPixels;
        _publication = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _item.IsRealized = true;
            _loader!.Request(_item);
            await _publication.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            _publication = null;
        }
    }

    /// <summary>Observes real dispatcher publication rather than guessing that a worker has finished.</summary>
    /// <param name="sender">The actual shared tile.</param><param name="args">The changed native presentation property.</param>
    private void OnItemChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(ThumbnailTile.PlaceholderGlyph)) return;
        if (_item.PlaceholderGlyph == "\uE783") _failurePublications++;
        if (_publication is not null && (_expectPixels ? _item.Thumbnail is not null :
                _item.Thumbnail is null && _item.PlaceholderGlyph == "\uE783"))
            _publication.TrySetResult();
    }

    /// <summary>Waits for normal-priority stale publication callbacks after the old worker has fully drained.</summary>
    /// <returns>Completion of a low-priority dispatcher marker, with a fixture timeout.</returns>
    private Task DrainDispatcherAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => completion.TrySetResult()))
            completion.TrySetException(new InvalidOperationException("The native failure probe dispatcher rejected its drain marker."));
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    /// <summary>Drains the active worker before releasing its source lease, including cleanup after failed assertions.</summary>
    /// <returns>Completion of the current loader and lease retirement.</returns>
    private async Task RetireCurrentLoaderAsync()
    {
        var loader = _loader;
        var lease = _lease;
        _loader = null;
        _lease = null;
        try
        {
            if (loader is not null) await loader.DisposeAsync();
        }
        finally
        {
            if (lease is not null) await lease.DisposeAsync();
        }
    }

    /// <summary>Records one independently observed invariant without treating a failed assertion as a successful run.</summary>
    /// <param name="stage">Stable assertion identifier.</param><param name="passed">The actual observed result.</param>
    private void Check(string stage, bool passed)
    {
        _assertions++;
        if (!passed) _failures++;
        Record(stage, passed);
    }

    /// <summary>Retains a fixture or cleanup failure in the exclusively owned evidence file.</summary>
    /// <param name="error">The actual failure.</param>
    private void ReportFailure(Exception error)
    {
        _failures++;
        Record("failure", false, error.ToString());
    }

    /// <summary>Appends invariant observation data without claiming execution of a real media decoder.</summary>
    /// <param name="stage">Event or assertion identifier.</param><param name="expected">Observed assertion, or null for an event.</param>
    /// <param name="error">Actual exception text, when present.</param>
    private void Record(string stage, bool? expected = null, string? error = null)
    {
        var entry = new { stage, expected, error, assertions = _assertions, failures = _failures,
            decodeCalls = Volatile.Read(ref _decodeCalls), failurePublications = _failurePublications,
            cacheStatistics = _loader?.CacheStatistics,
            processId = Environment.ProcessId, utc = DateTimeOffset.UtcNow,
            uiThread = DispatcherQueue.HasThreadAccess, mounted = _root.XamlRoot is not null,
            coverage = "native failed marker, negative cache hit/miss/trim, realized bitmap retention, final cache counters, source refresh, canceled and replaced stale failure" };
        File.AppendAllText(_receipt, JsonSerializer.Serialize(entry) + Environment.NewLine);
    }

    /// <summary>Releases held fixture gates, drains work, then retires the browser and actual native controls.</summary>
    /// <returns>Completion of the normal window-lifetime cleanup.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _root.Loaded -= OnLoaded;
        _heldRelease?.TrySetResult();
        _heldEntered?.TrySetCanceled();
        _publication?.TrySetCanceled();
        if (_run is not null) await _run;
        await RetireCurrentLoaderAsync();
        await _browser.DisposeAsync();
        _item.PropertyChanged -= OnItemChanged;
        _gallery.ItemsView.ItemsSource = null;
        _gallery.Dispose();
        Record("owners-released", _failures == 0);
    }

    /// <summary>Awaits the existing native window lifetime's retained shutdown operation.</summary>
    /// <returns>The same owner-cleanup completion used by ordinary window closure.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
