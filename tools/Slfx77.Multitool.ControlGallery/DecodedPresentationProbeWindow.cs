using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises retained native scaling, observer failure and departure during re-presentation through one real media owner.</summary>
/// <remarks>Native clocks provide all positions. The launcher must enforce a process deadline if native shutdown cannot drain.</remarks>
internal sealed class DecodedPresentationProbeWindow : Window, IAsyncDisposable
{
    private const string ExpectedObserverFailure = "Deliberate decoded presentation observer failure.";
    private static readonly JsonSerializerOptions ReportOptions = new() { WriteIndented = true };
    private readonly string _reportPath;
    private readonly ContentControl _root = new()
    {
        Padding = new Thickness(16), HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly NativeMediaPreview _preview = new()
    {
        Width = 256, Height = 480, HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top, ShowFilteringToggle = true, Volume = 0
    };
    private readonly DecodedMediaProbeDecoder _decoder = new();
    private readonly DecodedPresentationProbeDecoder _gatedDecoder;
    private readonly NativeMediaSession _media;
    private readonly WindowLifetime _lifetime;
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(45));
    private readonly JsonArray _checks = [];
    private readonly List<string> _failures = [];
    private readonly List<string> _expectedDiagnostics = [];
    private Task? _run;
    private int _factoryCalls;
    private int _replacementNotifications;
    private bool _throwNextNotification;
    private bool _completed;
    private bool _released;

    /// <summary>Reserves a new receipt and mounts the shared native preview without application-specific media generation.</summary>
    /// <param name="reportPath">A new JSON receipt path in an existing directory.</param>
    internal DecodedPresentationProbeWindow(string reportPath)
    {
        _reportPath = Path.GetFullPath(reportPath);
        using (File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { }
        _gatedDecoder = new(_decoder);
        _media = new(_preview);
        _media.Failed += OnMediaFailed;
        _media.PlayerReplaced += ThrowOnceOnReplacement;
        _media.PlayerReplaced += OnPlayerReplaced;
        _root.Content = _preview;
        Content = _root;
        Title = "Decoded presentation ownership probe";
        AppWindow.Resize(new SizeInt32(800, 620));
        _lifetime = new(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Starts once after the preview mounts and closes through the same production window lifetime used by consumers.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The real Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Checks real native re-presentation and decoder ownership, retaining every failed condition in the receipt.</summary>
    /// <returns>Completion of the bounded observations.</returns>
    private async Task RunAsync()
    {
        try
        {
            await WaitForAsync(() => _preview.IsLoaded && _preview.IsPresentationActive, "Mounted preview activation");
            await _media.PresentDecodedAsync(PrepareAsync, new VideoPresentationOptions(), cancellationToken: _shutdown.Token);
            await WaitForAsync(() => IsOpen() && _media.PresentationScale > 1, "Initial whole-scale presentation");
            var initialScale = _media.PresentationScale;
            Check("initial-scale-retains-decoder", _factoryCalls == 1 && _decoder.DisposeCalls == 0);

            var previous = _media.Player;
            _preview.Width = 448;
            await WaitForAsync(() => !ReferenceEquals(previous, _media.Player) && IsOpen() &&
                _media.PresentationScale > initialScale, "Resize re-presents the retained source");
            Check("resize-retains-source", _factoryCalls == 1 && _decoder.DisposeCalls == 0);

            previous = _media.Player;
            _preview.FilteringEnabled = true;
            await WaitForAsync(() => !ReferenceEquals(previous, _media.Player) && IsOpen() && _media.PresentationScale == 1,
                "Filtering presents the stored scale");
            Check("filtering-retains-source", _factoryCalls == 1 && _decoder.DisposeCalls == 0);

            previous = _media.Player;
            var notifications = _replacementNotifications;
            _throwNextNotification = true;
            _preview.FilteringEnabled = false;
            await WaitForAsync(() => !ReferenceEquals(previous, _media.Player) && IsOpen() &&
                _media.PresentationScale > 1 && _expectedDiagnostics.Count == 1, "Observer failure preserves adopted player");
            Check("throwing-observer-isolated", _replacementNotifications > notifications && _factoryCalls == 1 && _decoder.DisposeCalls == 0);
            _media.Play();
            await WaitForAsync(() => _media.Player!.PlaybackSession.PlaybackState == MediaPlaybackState.Playing &&
                _media.Player.PlaybackSession.Position >= TimeSpan.FromMilliseconds(250), "Real playback before departure race");
            Check("observer-failure-player-still-plays", true);

            previous = _media.Player;
            var heldSeek = _gatedDecoder.HoldNextOriginSeek();
            _preview.FilteringEnabled = true;
            await WaitForAsync(() => heldSeek.IsCompleted, "Origin seek held during re-presentation");
            await heldSeek;
            var epoch = _preview.PresentationVersion;
            _preview.Visibility = Visibility.Collapsed;
            await WaitForAsync(() => !_preview.IsPresentationActive && _preview.PresentationVersion > epoch, "Departure invalidates presentation intent");
            _preview.Visibility = Visibility.Visible;
            await WaitForAsync(() => _preview.IsPresentationActive, "Return while origin seek remains held");
            _gatedDecoder.ReleaseHeldSeek();
            await WaitForAsync(() => !ReferenceEquals(previous, _media.Player) && IsOpen() && _media.PresentationScale == 1,
                "Replacement opens after departure and return");
            await Task.Delay(350, _shutdown.Token);
            Check("departure-during-representation-keeps-zero-paused",
                _media.Player!.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
                _media.Player.PlaybackSession.Position == TimeSpan.Zero);
            Check("all-representations-use-one-decoder", _factoryCalls == 1 && _decoder.DisposeCalls == 0 && _decoder.LateCalls == 0);
            await _media.ClearAsync();
            Check("clear-retires-once", _media.Player is null && _decoder.DisposeCalls == 1 && _decoder.LateCalls == 0);
            _completed = true;
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Transfers the existing generated decoder through the actual portable session with bounded samples.</summary>
    /// <param name="cancellationToken">The native owner's selected-source lifetime.</param>
    /// <returns>The exclusively owned production decoded session.</returns>
    private async Task<IDecodedMediaSession> PrepareAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _factoryCalls++;
        try
        {
            return new DecodedMediaSession(_gatedDecoder, new DecodedMediaSessionLimits
            {
                MaximumVideoSampleBytes = 64 * 48 * 4, MaximumAudioFrames = 2048,
                MaximumAudioSampleBytes = 2048 * sizeof(float), MaximumRetainedVideoSamples = 2,
                MaximumRetainedAudioSamples = 2
            });
        }
        catch { await _gatedDecoder.DisposeAsync(); throw; }
    }

    /// <summary>Reports actual source opening from the current player, without fabricating clock progress.</summary>
    /// <returns>True after native metadata and seek capability are available.</returns>
    private bool IsOpen() => _media.Player is { } player && player.PlaybackSession.CanSeek &&
        player.PlaybackSession.NaturalDuration == TimeSpan.FromSeconds(3) && _decoder.VideoReads > 0 && _decoder.AudioReads > 0;

    /// <summary>Observes dispatcher and native state until the stated condition or a recorded failure occurs.</summary>
    /// <param name="ready">Read-only native state predicate.</param>
    /// <param name="description">Condition included in timeout evidence.</param>
    /// <returns>Completion when native state satisfies the condition.</returns>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (_failures.Count > 0) throw new InvalidOperationException(_failures[^1]);
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException($"{description}; scale={_media.PresentationScale}, state={_media.Player?.PlaybackSession.PlaybackState}, " +
                    $"position={_media.Player?.PlaybackSession.Position}, decoder={_decoder.Snapshot().ToJsonString()}");
            await Task.Delay(25, _shutdown.Token);
        }
        if (_failures.Count > 0) throw new InvalidOperationException(_failures[^1]);
    }

    /// <summary>Injects one known observer failure while leaving subsequent native replacements unmodified.</summary>
    /// <param name="sender">The production native owner.</param>
    /// <param name="args">The adoption notification.</param>
    private void ThrowOnceOnReplacement(object? sender, EventArgs args)
    {
        if (!_throwNextNotification) return;
        _throwNextNotification = false;
        throw new InvalidOperationException(ExpectedObserverFailure);
    }

    /// <summary>Counts notifications after the throwing observer to verify subscriber isolation.</summary>
    /// <param name="sender">The production native owner.</param>
    /// <param name="args">The adoption notification.</param>
    private void OnPlayerReplaced(object? sender, EventArgs args) => _replacementNotifications++;

    /// <summary>Separates the one deliberately injected diagnostic from all unexpected decoder or native failures.</summary>
    /// <param name="sender">The production native owner.</param>
    /// <param name="message">The original diagnostic description.</param>
    private void OnMediaFailed(object? sender, string message)
    {
        if (_expectedDiagnostics.Count == 0 && string.Equals(message, ExpectedObserverFailure, StringComparison.Ordinal))
            _expectedDiagnostics.Add(message);
        else ReportFailure(new InvalidOperationException(message));
    }

    /// <summary>Records an invariant together with the real scale and clock at the time of observation.</summary>
    /// <param name="name">Stable check identifier.</param>
    /// <param name="passed">The observed condition.</param>
    private void Check(string name, bool passed)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = passed, ["scale"] = _media.PresentationScale,
            ["positionTicks"] = _media.Player?.PlaybackSession.Position.Ticks });
        if (!passed) throw new InvalidOperationException("Decoded presentation probe failed: " + name);
    }

    /// <summary>Retains unexpected runtime or cleanup failures for the terminal receipt.</summary>
    /// <param name="error">The actual failure.</param>
    private void ReportFailure(Exception error) => _failures.Add(error.ToString());

    /// <summary>Cancels the controlled seek and observations, then drains the real native owner before retiring its preview.</summary>
    /// <returns>Completion of actual native ownership cleanup; no timeout substitutes for successful drain.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _shutdown.Cancel();
        _gatedDecoder.ReleaseHeldSeek();
        if (_run is not null) await _run;
        await _media.DisposeAsync();
        _media.Failed -= OnMediaFailed;
        _media.PlayerReplaced -= ThrowOnceOnReplacement;
        _media.PlayerReplaced -= OnPlayerReplaced;
        _preview.Dispose();
        _shutdown.Dispose();
        _released = true;
    }

    /// <summary>Writes final evidence after the actual window closes, including expected diagnostics and remaining parity gaps.</summary>
    /// <param name="sender">The probe window.</param>
    /// <param name="args">Its native closure event.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        var report = new
        {
            probe = "decoded-presentation", completed = _completed, released = _released, windowClosed = true,
            passed = _completed && _released && _failures.Count == 0, factoryCalls = _factoryCalls,
            replacementNotifications = _replacementNotifications, checks = _checks, decoder = _decoder.Snapshot(),
            expectedDiagnostics = _expectedDiagnostics, failures = _failures,
            remainingGaps = new[] { "Rendered pixel correspondence at noninteger DPI", "Private-codec parity", "Native detachment failure injection" }
        };
        File.WriteAllText(_reportPath, JsonSerializer.Serialize(report, ReportOptions));
    }

    /// <summary>Uses the same production window shutdown for explicit application retirement.</summary>
    /// <returns>The native window lifetime's idempotent cleanup.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
