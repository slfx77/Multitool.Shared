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

/// <summary>Exercises thumbnail cancellation and source ownership using the actual native loader and browser leases.</summary>
/// <remarks>An external harness must impose a process timeout when testing a potentially deadlocking regression.</remarks>
internal sealed class ThumbnailRetirementProbe : Window, IAsyncDisposable
{
    private readonly string _receipt;
    private readonly ContentControl _root = new();
    private readonly TextBlock _state = new() { Text = "Running thumbnail retirement probe." };
    private readonly ThumbnailGallery _gallery = new();
    private readonly GalleryThumbnailItem _item = new() { Reference = 1, DisplayName = "Held source thumbnail" };
    private readonly GalleryThumbnailItem _seed = new() { Reference = 0, DisplayName = "Retained cached thumbnail" };
    private readonly BrowserSession _browser = new();
    private readonly FolderAssetSource _source;
    private readonly AssetReference _reference;
    private readonly WindowLifetime _lifetime;
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _allowReturn = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _seedPublished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ThumbnailLoader<int>? _loader;
    private BrowserLease? _lease;
    private Task? _run;
    private Task? _reentrantClear;
    private Task? _reentrantDispose;
    private int _readAfterCancellation;
    private int _failures;
    private int _assertions;
    private bool _closing;

    /// <summary>Creates a native fixture and exclusively reserves its explicitly requested evidence file.</summary>
    /// <param name="receipt">A new JSON-lines file in an existing directory; no existing file is overwritten.</param>
    public ThumbnailRetirementProbe(string receipt)
    {
        _receipt = Path.GetFullPath(receipt);
        using (File.Open(_receipt, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _source = new FolderAssetSource(Path.GetDirectoryName(_receipt)!);
        _reference = new AssetReference(_source.Id, Path.GetFileName(_receipt));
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
        Title = "Thumbnail retirement probe";
        AutomationProperties.SetAutomationId(_state, "ThumbnailRetirement.State");
        AppWindow.Resize(new SizeInt32(640, 400));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        _seed.PropertyChanged += OnSeedChanged;
    }

    /// <summary>Runs the opt-in assertions once the window has a real dispatcher and XAML root.</summary>
    /// <param name="sender">The mounted native root control.</param>
    /// <param name="args">The first native loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        if (_closing) return;
        Record("ready");
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Holds a real decoder while retiring its loader and source, then verifies delayed release and publication rejection.</summary>
    /// <returns>Completion of all assertions; failures are recorded without claiming successful acceptance.</returns>
    private async Task RunAsync()
    {
        try
        {
            await _browser.ReplaceAsync(_source);
            _lease = _browser.AcquireCurrent() ?? throw new InvalidOperationException("The probe source was not published.");
            _loader = new ThumbnailLoader<int>(DispatcherQueue, 96, 1, 2, 4);
            _loader.BeginSession(DecodeHeld, _lease.Snapshot.CancellationToken);
            _gallery.ItemsView.ItemsSource = new[] { _seed, _item };
            _seed.IsRealized = true;
            _loader.Request(_seed);
            await _seedPublished.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var seedBitmap = _seed.Thumbnail;
            Check("seed-realized-and-cached", seedBitmap is not null &&
                _loader.CacheStatistics == new CacheStatistics(1, 4, 0, 1, 0));
            _item.IsRealized = true;
            _loader.Request(_item);
            await _entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Check("decoder-entered", !_allowReturn.Task.IsCompleted);

            var clear = _loader.ClearSessionAsync().AsTask();
            var disposal = _loader.DisposeAsync().AsTask();
            Check("overlapping-drains-pending", !clear.IsCompleted && !disposal.IsCompleted &&
                _reentrantClear is { IsCompleted: false } && _reentrantDispose is { IsCompleted: false });
            Check("same-retirement-retained", ReferenceEquals(clear, disposal) &&
                ReferenceEquals(disposal, _loader.DisposeAsync().AsTask()));
            Check("detached-cache-observed-during-drain",
                _loader.CacheStatistics == new CacheStatistics(1, 4, 0, 2, 0));
            var pressure = await Task.Run(() =>
            {
                var removed = _loader.TrimCacheToBytes(0);
                return (Removed: removed, Statistics: _loader.CacheStatistics,
                    OffThread: !DispatcherQueue.HasThreadAccess);
            });
            Check("off-thread-detached-cache-trim", pressure.OffThread && pressure.Removed == 4 &&
                pressure.Statistics == new CacheStatistics(0, 0, 0, 2, 1));
            Check("trim-preserves-retirement-and-realized-image", !clear.IsCompleted && !disposal.IsCompleted &&
                !_allowReturn.Task.IsCompleted && _seed.IsRealized && ReferenceEquals(seedBitmap, _seed.Thumbnail));
            await _browser.DisposeAsync();
            Check("source-retired-token-canceled", _lease.Snapshot.CancellationToken.IsCancellationRequested);
            Check("source-open-before-drain", CanOpenSource());

            _allowReturn.TrySetResult();
            await Task.WhenAll(clear, disposal, _reentrantClear!, _reentrantDispose!).WaitAsync(TimeSpan.FromSeconds(10));
            Check("decoder-read-before-source-release", Volatile.Read(ref _readAfterCancellation) == 1);
            Check("source-open-after-drain-before-lease-release", CanOpenSource());
            await _lease.DisposeAsync();
            Check("source-closed-after-lease-release", !CanOpenSource());
            await DrainDispatcherAsync();
            Check("late-canceled-pixels-not-published", _item.Thumbnail is null);
            Check("disposed-counters-retained-with-zero-residency",
                _loader.CacheStatistics == new CacheStatistics(0, 0, 0, 2, 1) && _loader.TrimCacheToBytes(0) == 0);
            Check("retirement-preserves-realized-image", ReferenceEquals(seedBitmap, _seed.Thumbnail));
            Record("complete", _failures == 0 && !_closing);
        }
        catch (Exception exception)
        {
            ReportFailure(exception);
        }
        finally
        {
            _allowReturn.TrySetResult();
        }
    }

    /// <summary>Seeds one cached image, then holds a second decode until after cancellation to test retained source ownership.</summary>
    /// <param name="reference">The native tile's generated fixture identity.</param>
    /// <param name="cellPixels">The actual loader's requested output extent.</param>
    /// <param name="token">The actual worker token whose callback exercises synchronous cancellation reentry.</param>
    /// <returns>One green seed pixel, or one late red pixel that the canceled session must reject.</returns>
    private DecodedImage DecodeHeld(int reference, int cellPixels, CancellationToken token)
    {
        if (reference == 0)
        {
            token.ThrowIfCancellationRequested();
            return new DecodedImage(1, 1, new byte[] { 0, 255, 0, 255 });
        }
        using var registration = token.Register(OnCancellation);
        _entered.TrySetResult();
        if (!_allowReturn.Task.Wait(TimeSpan.FromSeconds(15)))
            throw new TimeoutException("The probe decoder was not released within its fixture deadline.");
        if (token.IsCancellationRequested && CanOpenSource())
            Interlocked.Exchange(ref _readAfterCancellation, 1);
        return new DecodedImage(1, 1, new byte[] { 255, 0, 0, 255 });
    }

    /// <summary>Signals after the actual UI publication has installed the seed bitmap and its presentation state.</summary>
    /// <param name="sender">The cached seed tile.</param>
    /// <param name="args">The shared tile property notification.</param>
    private void OnSeedChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ThumbnailTile.PlaceholderGlyph) && _seed.Thumbnail is not null)
            _seedPublished.TrySetResult();
    }

    /// <summary>Reenters the same loader during cancellation, observing published async ownership and rejected synchronous self-waits.</summary>
    private void OnCancellation()
    {
        Check("cancellation-on-owning-thread", DispatcherQueue.HasThreadAccess);
        Check("synchronous-clear-rejected", RejectsSelfWait(_loader!.ClearSession));
        Check("synchronous-dispose-rejected", RejectsSelfWait(_loader.Dispose));
        Check("synchronous-replacement-rejected", RejectsSelfWait(() => _loader.BeginSession(DecodeHeld)));
        _reentrantClear = _loader.ClearSessionAsync().AsTask();
        _reentrantDispose = _loader.DisposeAsync().AsTask();
        Check("reentrant-retirement-published", !_reentrantClear.IsCompleted && !_reentrantDispose.IsCompleted);
    }

    /// <summary>Verifies that a lifecycle callback rejects its own synchronous wait using the documented failure type.</summary>
    /// <param name="action">A synchronous lifecycle operation on the currently retiring loader.</param>
    /// <returns>Whether the operation reported InvalidOperationException instead of completing or waiting.</returns>
    private static bool RejectsSelfWait(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }

    /// <summary>Uses an actual asset open to distinguish a retained folder source from its disposed state.</summary>
    /// <returns>True while the source admits reads; false only after its disposal guard rejects the open.</returns>
    private bool CanOpenSource()
    {
        try
        {
            using var stream = _source.OpenReadAsync(_reference).GetAwaiter().GetResult();
            return stream.ReadByte() >= 0;
        }
        catch (ObjectDisposedException) { return false; }
    }

    /// <summary>Waits for a low-priority native dispatcher marker after the canceled worker has completely drained.</summary>
    /// <returns>Completion after pending normal-priority thumbnail publication callbacks have had an opportunity to run.</returns>
    private Task DrainDispatcherAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => completion.TrySetResult()))
            completion.TrySetException(new InvalidOperationException("The native probe dispatcher rejected its drain marker."));
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    /// <summary>Records one invariant assertion without discarding later lifecycle evidence.</summary>
    /// <param name="stage">The invariant assertion identifier.</param>
    /// <param name="passed">The assertion result from the actual source or loader state.</param>
    private void Check(string stage, bool passed)
    {
        _assertions++;
        if (!passed) _failures++;
        Record(stage, passed);
    }

    /// <summary>Appends the exact development failure without converting it into a successful receipt.</summary>
    /// <param name="exception">The actual fixture or native owner-cleanup failure.</param>
    private void ReportFailure(Exception exception)
    {
        _failures++;
        Record("failure", false, exception.ToString());
    }

    /// <summary>Appends invariant state to the exclusively created local evidence file.</summary>
    /// <param name="stage">The fixture event or assertion identifier.</param>
    /// <param name="expected">The observed assertion result, or null for a lifecycle event.</param>
    /// <param name="error">An actual exception string, or null.</param>
    private void Record(string stage, bool? expected = null, string? error = null)
    {
        var entry = new { stage, expected, error, assertions = _assertions, failures = _failures,
            processId = Environment.ProcessId, utc = DateTimeOffset.UtcNow,
            cacheStatistics = _loader?.CacheStatistics,
            uiThread = DispatcherQueue.HasThreadAccess, mounted = _root.XamlRoot is not null,
            coverage = "held decoder, reentrant and overlapping retirement, detached cache accounting and pressure trim, real source lease, late canceled result" };
        File.AppendAllText(_receipt, JsonSerializer.Serialize(entry) + Environment.NewLine);
    }

    /// <summary>Releases a held decoder, drains all actual workers, then retires the lease and native presentation.</summary>
    /// <returns>Completion after decoder ownership, source ownership, and native presentation have been retired.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _closing = true;
        _root.Loaded -= OnLoaded;
        _allowReturn.TrySetResult();
        if (_run is not null) await _run;
        if (_loader is not null) await _loader.DisposeAsync();
        if (_lease is not null) await _lease.DisposeAsync();
        await _browser.DisposeAsync();
        _seed.PropertyChanged -= OnSeedChanged;
        _gallery.ItemsView.ItemsSource = null;
        _gallery.Dispose();
        Record("owners-released", _failures == 0);
    }

    /// <summary>Awaits the same native window cleanup if the development application disposes the fixture explicitly.</summary>
    /// <returns>The window's retained cleanup task.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
