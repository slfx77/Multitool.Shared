using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises actual Windows and FFmpeg track selection through the production native session's public API.</summary>
/// <remarks>The launcher must provide a bounded process watchdog. Polling only observes the native playback clock.</remarks>
internal sealed class MediaTrackSelectionProbeWindow : Window, IAsyncDisposable
{
    private readonly string _reportPath;
    private readonly string _nativePath;
    private readonly string _decodedPath;
    private readonly ContentControl _root = new();
    private readonly TextBlock _state = new() { Text = "Opening actual native track selection fixture." };
    private readonly NativeMediaPreview _preview = new() { Volume = 0 };
    private readonly NativeMediaSession _media;
    private readonly WindowLifetime _lifetime;
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(45));
    private readonly JsonArray _checks = [];
    private readonly JsonArray _nativeTracks = [];
    private readonly List<string> _failures = [];
    private readonly ConsoleTraceListener _diagnostics = new(useErrorStream: true);
    private readonly TaskCompletionSource _timelineEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _timelineRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly JsonObject _timelineObservation = new();
    private MediaTrackSelectionProbeDecoder? _timelineDecoder;
    private int _timelineFactoryCalls;
    private int _timelineDecoderOpenCalls;
    private CancellationTokenSource? _decodedLifetime;
    private MediaTrackSelectionProbeDecoder? _decoder;
    private Task? _run;
    private bool _completed;
    private bool _released;

    /// <summary>Reserves one evidence file and mounts the existing native session over caller-supplied tiny fixtures.</summary>
    /// <param name="reportPath">A new report path in an existing evidence directory.</param>
    /// <param name="nativePath">The synthetic H.264/AAC MP4 with two tracks of each kind.</param>
    /// <param name="decodedPath">The synthetic FFV1/PCM Matroska with four offset tracks.</param>
    internal MediaTrackSelectionProbeWindow(string reportPath, string nativePath, string decodedPath)
    {
        _reportPath = Path.GetFullPath(reportPath);
        _nativePath = Path.GetFullPath(nativePath);
        _decodedPath = Path.GetFullPath(decodedPath);
        using var reservation = File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        _media = new NativeMediaSession(_preview);
        _media.FailureReported += OnMediaFailure;
        var layout = new Grid { Padding = new Thickness(16), RowSpacing = 12 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition());
        layout.Children.Add(_state);
        Grid.SetRow(_preview, 1);
        layout.Children.Add(_preview);
        _root.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _root.VerticalContentAlignment = VerticalAlignment.Stretch;
        _root.Content = layout;
        Content = _root;
        Title = "Native media track selection probe";
        AutomationProperties.SetAutomationId(_state, "MediaTrackSelectionProbe.State");
        AutomationProperties.SetAutomationId(_preview, "MediaTrackSelectionProbe.Preview");
        AppWindow.Resize(new SizeInt32(720, 540));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Runs the bounded observations once after the production preview is mounted.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        Trace.Listeners.Add(_diagnostics);
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Exercises native identity replacement and real decoded ownership before closing through the normal window lifetime.</summary>
    private async Task RunAsync()
    {
        try
        {
            await WaitForAsync(() => _preview.IsLoaded && _preview.IsPresentationActive, "Preview activation");
            await CheckNativeAsync();
            await CheckDecodedAsync();
            await _media.ClearAsync();
            Check("all-inputs-drained", _media.Player is null && _decoder is { DisposeCalls: 1, LateCalls: 0 });
            Check("independent-timeline-owner-drained", _timelineDecoder is { DisposeCalls: 1, LateCalls: 0 } &&
                Volatile.Read(ref _timelineFactoryCalls) == 1 && Volatile.Read(ref _timelineDecoderOpenCalls) == 1);
            using (File.Open(_nativePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            using (File.Open(_decodedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            Check("fixture-files-released", true);
            _completed = true;
            _state.Text = "Native track selection probe passed; closing.";
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Checks actual Windows collections, per-kind indices, selection changes and retired-item identity rejection.</summary>
    private async Task CheckNativeAsync()
    {
        await OpenNativeAsync();
        await WaitForAsync(() => _media.Tracks.Count == 4 && _media.Player?.PlaybackSession.NaturalDuration > TimeSpan.Zero,
            "All native audio/video tracks");
        var tracks = _media.Tracks.ToArray();
        foreach (var track in tracks)
            _nativeTracks.Add(new JsonObject
            {
                ["id"] = track.Id, ["kind"] = track.Kind.ToString(), ["nativeIndex"] = track.NativeIndex,
                ["nativeId"] = track.NativeId, ["label"] = track.Label, ["language"] = track.Language,
                ["codec"] = track.Codec, ["supported"] = track.IsSupported, ["unsupportedReason"] = track.UnsupportedReason
            });
        Check("native-actual-track-catalog", tracks.All(track => track.IsSupported && track.Codec != "unknown") &&
            tracks.Select(track => track.Id).Distinct(StringComparer.Ordinal).Count() == 4);
        foreach (var kind in new[] { DecodedMediaKind.Audio, DecodedMediaKind.Video })
            Check("native-" + kind.ToString().ToLowerInvariant() + "-collection-indices",
                tracks.Where(track => track.Kind == kind).Select(track => track.NativeIndex).Order().SequenceEqual(new int?[] { 0, 1 }));
        var oldSelection = _media.TrackSelection;
        var selected = new DecodedMediaTrackSelection(
            tracks.Single(track => track.Kind == DecodedMediaKind.Video && track.Id != oldSelection.VideoTrackId).Id,
            tracks.Single(track => track.Kind == DecodedMediaKind.Audio && track.Id != oldSelection.AudioTrackId).Id);
        var player = _media.Player;
        await _media.SelectTracksAsync(selected);
        Check("native-selection-retains-player", ReferenceEquals(player, _media.Player) && _media.TrackSelection == selected);
        await OpenNativeAsync();
        await WaitForAsync(() => _media.Tracks.Count == 4 && _media.Player?.PlaybackSession.NaturalDuration > TimeSpan.Zero,
            "Replacement native item tracks");
        Check("native-item-identities-are-distinct", !_media.Tracks.Any(track => tracks.Any(old => old.Id == track.Id)));
        var replacement = _media.Player;
        var rejected = false;
        try { await _media.SelectTracksAsync(selected); }
        catch (ArgumentException) { rejected = true; }
        Check("retired-native-selection-rejected", rejected && ReferenceEquals(replacement, _media.Player));
    }

    /// <summary>Changes actual decoded formats while retaining their owning decoder, then exercises pane departure and source cancellation.</summary>
    private async Task CheckDecodedAsync()
    {
        _decodedLifetime = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        await _media.ReplaceAsync(async token =>
        {
            var provider = CreateDecodedProvider();
            var actual = await provider.TryOpenAsync(new MediaDecoderInput(_decodedPath, Path.GetFileName(_decodedPath)), token)
                ?? throw new InvalidOperationException("The real decoder did not admit the four-track fixture.");
            _decoder = new MediaTrackSelectionProbeDecoder(actual);
            DecodedMediaSession? session = null;
            try
            {
                session = new DecodedMediaSession(_decoder);
                return PreparedMediaInput.FromDecoded(session, maximumBufferedSamples: 6,
                    maximumBufferedBytes: 1024 * 1024, presentationScale: 16).WithTimelineSource(OpenTimelineAsync);
            }
            catch
            {
                if (session is not null) await session.DisposeAsync();
                else await _decoder.DisposeAsync();
                throw;
            }
        }, cancellationToken: _decodedLifetime.Token);
        await WaitForAsync(() => _media.Tracks.Count == 4 &&
            _media.Player?.PlaybackSession.PlaybackState == MediaPlaybackState.Paused, "Real decoded A/V opening");
        Check("decoded-full-catalog", _media.Tracks.All(track => track.IsSupported) &&
            _media.TrackSelection == new DecodedMediaTrackSelection("stream:2", "stream:3"));
        var decoder = _decoder!;
        var originalPlayer = _media.Player;
        await _timelineEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), _shutdown.Token);
        _timelineObservation["originalDurationTicks"] = decoder.Description.Duration?.Ticks;
        _timelineObservation["initialNativeDurationTicks"] = originalPlayer!.PlaybackSession.NaturalDuration.Ticks;
        _timelineObservation["initialNativeCanSeek"] = originalPlayer.PlaybackSession.CanSeek;
        Check("decoded-original-duration-unknown-before-scan", decoder.Description.Duration is null &&
            originalPlayer.PlaybackSession.NaturalDuration == TimeSpan.Zero && !originalPlayer.PlaybackSession.CanSeek &&
            Volatile.Read(ref _timelineFactoryCalls) == 1 && Volatile.Read(ref _timelineDecoderOpenCalls) == 0);
        _media.Play();
        await WaitForAsync(() => decoder is { VideoReads: > 0, AudioReads: > 0 } &&
            _media.Player?.PlaybackSession.PlaybackState == MediaPlaybackState.Playing &&
            _media.Player.PlaybackSession.Position >= TimeSpan.FromMilliseconds(100), "Decoded samples and native clock");
        _timelineObservation["playbackBeforeScan"] = new JsonObject
        {
            ["nativeState"] = _media.Player!.PlaybackSession.PlaybackState.ToString(),
            ["positionTicks"] = _media.Player.PlaybackSession.Position.Ticks,
            ["videoReads"] = decoder.VideoReads, ["audioReads"] = decoder.AudioReads,
            ["factoryCalls"] = Volatile.Read(ref _timelineFactoryCalls),
            ["decoderOpenCalls"] = Volatile.Read(ref _timelineDecoderOpenCalls)
        };
        Check("decoded-playback-precedes-timeline-scan", !_timelineRelease.Task.IsCompleted && _timelineDecoder is null &&
            Volatile.Read(ref _timelineDecoderOpenCalls) == 0 && decoder is { VideoReads: > 0, AudioReads: > 0 });
        _media.Pause();
        var oldPosition = _media.Player!.PlaybackSession.Position;
        _timelineRelease.SetResult();
        await WaitForAsync(() => _media.Player?.PlaybackSession.CanSeek == true &&
            _media.Player.PlaybackSession.NaturalDuration == TimeSpan.FromMilliseconds(750), "Native seek range from independent EOF");
        _timelineObservation["nativeDurationAfterScanTicks"] = _media.Player!.PlaybackSession.NaturalDuration.Ticks;
        _timelineObservation["nativeCanSeekAfterScan"] = _media.Player.PlaybackSession.CanSeek;
        _timelineObservation["originalDurationAfterScanTicks"] = decoder.Description.Duration?.Ticks;
        Check("decoded-exact-timeline-published-after-independent-retirement", decoder.Description.Duration is null &&
            _timelineDecoder is { DisposeCalls: 1, LateCalls: 0, VideoReads: > 0, AudioReads: > 0 } &&
            !ReferenceEquals(decoder, _timelineDecoder) && Volatile.Read(ref _timelineDecoderOpenCalls) == 1);
        var alternate = new DecodedMediaTrackSelection("stream:0", "stream:1");
        await _media.SelectTracksAsync(alternate);
        await WaitForAsync(() => _media.Player is { } replacement && replacement.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            replacement.PlaybackSession.Position >= oldPosition - TimeSpan.FromMilliseconds(30), "Replacement bridge restored position");
        Check("decoded-selection-retains-owner", decoder.DisposeCalls == 0 && decoder.LateCalls == 0 &&
            !ReferenceEquals(originalPlayer, _media.Player) && _media.TrackSelection == alternate);
        Check("decoded-clock-origin-stable", decoder.Description.TimelineOrigin == TimeSpan.FromSeconds(2));
        var audioOnly = new DecodedMediaTrackSelection(null, "stream:1");
        await _media.SelectTracksAsync(audioOnly);
        Check("decoded-one-kind-disabled", _media.TrackSelection == audioOnly && decoder.DisposeCalls == 0 && _preview.IsAudioOnly);

        _media.Play();
        var entered = decoder.BlockNextSeek();
        var pending = _media.SelectTracksAsync(new DecodedMediaTrackSelection("stream:2", "stream:3"));
        await entered.WaitAsync(TimeSpan.FromSeconds(10), _shutdown.Token);
        _preview.Visibility = Visibility.Collapsed;
        await WaitForAsync(() => !_preview.IsPresentationActive, "Pane departure during selection");
        decoder.ReleaseBlockedSeek();
        await pending.WaitAsync(TimeSpan.FromSeconds(10), _shutdown.Token);
        await WaitForAsync(() => _media.Player?.PlaybackSession.PlaybackState == MediaPlaybackState.Paused,
            "Hidden replacement remains paused");
        Check("departure-does-not-resume-selection", _media.Player!.PlaybackSession.Position == TimeSpan.Zero && decoder.DisposeCalls == 0);
        _preview.Visibility = Visibility.Visible;
        await WaitForAsync(() => _preview.IsPresentationActive, "Preview restored after selection");

        entered = decoder.BlockNextSeek();
        pending = _media.SelectTracksAsync(alternate);
        await entered.WaitAsync(TimeSpan.FromSeconds(10), _shutdown.Token);
        _decodedLifetime.Cancel();
        await pending.WaitAsync(TimeSpan.FromSeconds(10), _shutdown.Token);
        await WaitForAsync(() => _media.Player is null && decoder.DisposeCalls == 1, "Canceled selection drains decoder owner");
        Check("source-cancellation-retires-selection", decoder.CanceledSeeks == 1 && decoder.LateCalls == 0);
        var retiredReads = decoder.VideoReads + decoder.AudioReads;
        await OpenNativeAsync();
        await WaitForAsync(() => _media.Tracks.Count == 4 && _media.Player?.PlaybackSession.NaturalDuration > TimeSpan.Zero,
            "Native input after canceled decoded selection");
        Check("retired-decoder-cannot-change-replacement", decoder.VideoReads + decoder.AudioReads == retiredReads &&
            decoder.LateCalls == 0 && _media.Tracks.All(track => track.Id.StartsWith("native-item:", StringComparison.Ordinal)));
        Check("decoded-selections-reuse-independent-timeline", Volatile.Read(ref _timelineFactoryCalls) == 1 &&
            Volatile.Read(ref _timelineDecoderOpenCalls) == 1 && _timelineDecoder is { DisposeCalls: 1, LateCalls: 0 });
    }

    /// <summary>Opens the real codec provider explicitly supplied by the bounded fixture launcher.</summary>
    /// <returns>A provider using the configured local FFmpeg and ffprobe executables, with no downloads.</returns>
    private static FfmpegDecoderProvider CreateDecodedProvider() => new(
        Environment.GetEnvironmentVariable("MULTITOOL_FFMPEG") ?? throw new InvalidOperationException("Set MULTITOOL_FFMPEG for this probe."),
        Environment.GetEnvironmentVariable("MULTITOOL_FFPROBE") ?? throw new InvalidOperationException("Set MULTITOOL_FFPROBE for this probe."));

    /// <summary>Defers an independent real EOF scanner until native playback has demonstrated sample and clock progress.</summary>
    /// <param name="token">The production timeline job's lifetime, which also cancels the gate during shutdown.</param>
    /// <returns>A separately owned session over the unchanged fixture, never the playback session or a duration override.</returns>
    private async ValueTask<IDecodedMediaSession> OpenTimelineAsync(CancellationToken token)
    {
        Interlocked.Increment(ref _timelineFactoryCalls);
        _timelineEntered.TrySetResult();
        await _timelineRelease.Task.WaitAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _timelineDecoderOpenCalls);
        var actual = await CreateDecodedProvider().TryOpenAsync(
            new MediaDecoderInput(_decodedPath, Path.GetFileName(_decodedPath)), token).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The independent timeline decoder did not admit the unchanged fixture.");
        var observed = new MediaTrackSelectionProbeDecoder(actual);
        _timelineDecoder = observed;
        try { return new DecodedMediaSession(observed); }
        catch { await observed.DisposeAsync().ConfigureAwait(false); throw; }
    }

    /// <summary>Opens the real Windows-supported fixture through the production direct-file factory.</summary>
    private Task OpenNativeAsync() => _media.ReplaceAsync(token =>
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(PreparedMediaInput.FromFile(_nativePath));
    }, cancellationToken: _shutdown.Token);

    /// <summary>Polls actual native observations with an independent bounded deadline and no presentation-time advancement.</summary>
    /// <param name="ready">The read-only state predicate.</param><param name="description">The expected native state.</param>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (_failures.Count != 0) throw new InvalidOperationException(_failures[^1]);
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException($"{description}; tracks={_media.Tracks.Count}, state={_media.Player?.PlaybackSession.PlaybackState}, position={_media.Player?.PlaybackSession.Position}.");
            await Task.Delay(25, _shutdown.Token);
        }
    }

    /// <summary>Records a real observed condition and makes any failed assertion prevent acceptance.</summary>
    /// <param name="name">Stable check identity.</param><param name="passed">The observed result.</param>
    private void Check(string name, bool passed)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = passed,
            ["positionTicks"] = _media.Player?.PlaybackSession.Position.Ticks });
        if (!passed) throw new InvalidOperationException("Native track selection check failed: " + name);
    }

    /// <summary>Preserves unrecovered native/session failures through the public structured failure event.</summary>
    private void OnMediaFailure(object? sender, Exception error) => ReportFailure(error);

    /// <summary>Retains actual execution or shutdown failures in the final report.</summary>
    /// <param name="error">The original failure and its stack.</param>
    private void ReportFailure(Exception error)
    {
        _failures.Add(error.ToString());
        _state.Text = error.Message;
    }

    /// <summary>Cancels deferred work and drains all production native owners before closing their mounted controls.</summary>
    private async Task ReleaseOwnersAsync()
    {
        _shutdown.Cancel();
        _decodedLifetime?.Cancel();
        _decoder?.ReleaseBlockedSeek();
        if (_run is not null) await _run;
        await _media.DisposeAsync();
        _media.FailureReported -= OnMediaFailure;
        _preview.Dispose();
        _decodedLifetime?.Dispose();
        _shutdown.Dispose();
        _released = true;
    }

    /// <summary>Writes acceptance evidence only after the real window has closed through complete owner retirement.</summary>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        Trace.Listeners.Remove(_diagnostics);
        _diagnostics.Dispose();
        var failures = new JsonArray();
        foreach (var failure in _failures) failures.Add(failure);
        var report = new JsonObject
        {
            ["probe"] = "native-media-track-selection", ["completed"] = _completed, ["released"] = _released,
            ["windowClosed"] = true, ["passed"] = _completed && _released && _failures.Count == 0,
            ["nativeFixture"] = _nativePath, ["decodedFixture"] = _decodedPath, ["nativeTracks"] = _nativeTracks,
            ["checks"] = _checks, ["decoderDisposeCalls"] = _decoder?.DisposeCalls,
            ["decoderLateCalls"] = _decoder?.LateCalls, ["canceledSeeks"] = _decoder?.CanceledSeeks,
            ["timeline"] = _timelineObservation,
            ["timelineFactoryCalls"] = Volatile.Read(ref _timelineFactoryCalls),
            ["timelineDecoderOpenCalls"] = Volatile.Read(ref _timelineDecoderOpenCalls),
            ["timelineDecoderDisposeCalls"] = _timelineDecoder?.DisposeCalls,
            ["timelineDecoderLateCalls"] = _timelineDecoder?.LateCalls,
            ["timelineVideoReads"] = _timelineDecoder?.VideoReads,
            ["timelineAudioReads"] = _timelineDecoder?.AudioReads,
            ["failures"] = failures,
            ["remainingGaps"] = new JsonArray("Rendered pixel and audio synchronization measurements", "Game/private-corpus track coverage")
        };
        File.WriteAllText(_reportPath, report.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Uses the production window lifetime when the gallery application retires this probe.</summary>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
