using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;
using Slfx77.Multitool.WinUI.Shell;
using Windows.Graphics;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises custom decoded media through the actual stock native player and shared preview owner.</summary>
/// <remarks>The launcher must enforce a process timeout. Polling observes native state and never advances a presentation clock.</remarks>
internal sealed class DecodedMediaProbeWindow : Window, IAsyncDisposable
{
    private readonly string _reportPath;
    private readonly string? _startupProfile;
    private readonly ContentControl _root = new();
    private readonly TextBlock _state = new() { Text = "Opening synthetic decoded media." };
    private readonly NativeMediaPreview _preview = new() { Volume = 0 };
    private readonly NativeMediaSession _media;
    private readonly WindowLifetime _lifetime;
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(45));
    private readonly DecodedMediaProbeDecoder _first;
    private readonly DecodedMediaProbeDecoder _second = new();
    private readonly JsonArray _checks = [];
    private readonly List<string> _failures = [];
    private readonly ConsoleTraceListener _diagnostics = new(useErrorStream: true);
    private Task? _run;
    private MediaPlaybackSession? _observedPlayback;
    private MediaPlayer? _observedPlayer;
    private DecodedMediaStreamSource? _observedBridge;
    private MediaStreamSource? _observedStream;
    private JsonObject? _startupSnapshot;
    private int _audioSampleRequests;
    private int _videoSampleRequests;
    private int _nativeSeekCompletions;
    private int _nativeEnds;
    private bool _completed;
    private bool _released;

    /// <summary>Reserves a new evidence file and mounts one production native preview with a single playback owner.</summary>
    /// <param name="reportPath">A new JSON report path in an existing directory.</param>
    /// <param name="startupProfile">An optional stereo startup comparison; omission retains the complete lifecycle probe.</param>
    public DecodedMediaProbeWindow(string reportPath, string? startupProfile = null)
    {
        _startupProfile = startupProfile;
        _first = startupProfile switch
        {
            null => new(),
            "48000-stereo-first-frame" => new(48000, 2, true),
            "48000-stereo-full" => new(48000, 2),
            "44100-stereo-first-frame" => new(44100, 2, true),
            "44100-stereo-full" => new(44100, 2),
            _ => throw new ArgumentException("Unknown decoded-media startup profile.", nameof(startupProfile))
        };
        _reportPath = Path.GetFullPath(reportPath);
        using var reservation = File.Open(_reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        _media = new NativeMediaSession(_preview);
        _media.Failed += OnMediaFailed;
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
        Title = "Decoded native media probe";
        AutomationProperties.SetAutomationId(_state, "DecodedMediaProbe.State");
        AutomationProperties.SetAutomationId(_preview, "DecodedMediaProbe.Preview");
        AppWindow.Resize(new SizeInt32(720, 540));
        _lifetime = new WindowLifetime(this, _root, ReleaseOwnersAsync, ReportFailure);
        _root.Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>Runs once after the native preview is mounted and then closes through the existing ownership coordinator.</summary>
    /// <param name="sender">The mounted root.</param>
    /// <param name="args">The real XAML Loaded notification.</param>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _root.Loaded -= OnLoaded;
        Trace.Listeners.Add(_diagnostics);
        _run = RunAsync();
        await _run;
        await _lifetime.CloseAsync();
    }

    /// <summary>Observes native sample delivery, elapsed playback, coordinated seeking, replacement and complete input retirement.</summary>
    /// <returns>Completion of bounded checks, with failures retained for final evidence.</returns>
    private async Task RunAsync()
    {
        try
        {
            await WaitForAsync(() => _preview.IsLoaded && _preview.IsPresentationActive, "Preview presentation activation");
            await OpenAsync(_first);
            var player = _media.Player ?? throw new InvalidOperationException("Native media owner did not adopt a player.");
            _observedPlayback = player.PlaybackSession;
            _observedPlayback.SeekCompleted += OnNativeSeekCompleted;
            _observedPlayer = player;
            player.MediaEnded += OnNativeEnded;
            await WaitForAsync(() => player.PlaybackSession.NaturalDuration > TimeSpan.Zero &&
                _first.VideoReads > 0 && _first.AudioReads > 0, "Opening and both native sample streams");
            Check("native-open", player.PlaybackSession.NaturalDuration == TimeSpan.FromSeconds(3),
                player.PlaybackSession.Position);
            _media.Play();
            if (_startupProfile is not null)
            {
                var commands = ReadField<NativeDecodedSeekCoordinator?>(_media, "_seekCommands");
                Check("play-request-forwarded", _preview.IsPresentationActive && commands?.IsPlayIntended == true,
                    player.PlaybackSession.Position);
            }
            await WaitForAsync(() => player.PlaybackSession.Position >= TimeSpan.FromMilliseconds(200), "Native playback clock advancement");
            Check("native-clock", player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing,
                player.PlaybackSession.Position);
            if (_startupProfile is not null)
            {
                CaptureStartupSnapshot("clock-advanced");
                _completed = true;
                _state.Text = "Decoded startup comparison completed; closing.";
                return;
            }

            _media.Pause();
            var seeks = _first.SeekCalls;
            var nativeSeeks = Volatile.Read(ref _nativeSeekCompletions);
            _media.Seek(TimeSpan.FromMilliseconds(1650), resumePlayback: true);
            await WaitForAsync(() => _first.SeekCalls > seeks &&
                Volatile.Read(ref _nativeSeekCompletions) > nativeSeeks &&
                player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing &&
                player.PlaybackSession.Position >= TimeSpan.FromMilliseconds(1750), "Native explicit seek and resumed clock");
            Check("explicit-seek", true, player.PlaybackSession.Position);

            _media.Pause();
            seeks = _first.SeekCalls;
            nativeSeeks = Volatile.Read(ref _nativeSeekCompletions);
            _media.Seek(TimeSpan.Zero, resumePlayback: true);
            await WaitForAsync(() => _first.SeekCalls > seeks &&
                Volatile.Read(ref _nativeSeekCompletions) > nativeSeeks &&
                player.PlaybackSession.Position is var position && position >= TimeSpan.FromMilliseconds(100) &&
                position < TimeSpan.FromSeconds(1), "Native replay from zero");
            Check("replay", true, player.PlaybackSession.Position);

            _media.Pause();
            nativeSeeks = Volatile.Read(ref _nativeSeekCompletions);
            _media.Seek(TimeSpan.FromSeconds(1), resumePlayback: true);
            _media.Pause();
            await WaitForAsync(() => Volatile.Read(ref _nativeSeekCompletions) > nativeSeeks &&
                player.PlaybackSession.Position >= TimeSpan.FromSeconds(1), "Paused seek cancellation");
            await Task.Delay(150, _shutdown.Token);
            Check("pause-cancels-pending-resume", player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused,
                player.PlaybackSession.Position);

            nativeSeeks = Volatile.Read(ref _nativeSeekCompletions);
            _media.Seek(TimeSpan.FromSeconds(2), resumePlayback: true);
            _media.Seek(TimeSpan.FromMilliseconds(500), resumePlayback: true);
            await WaitForAsync(() => Volatile.Read(ref _nativeSeekCompletions) > nativeSeeks &&
                player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing &&
                player.PlaybackSession.Position is var finalPosition && finalPosition >= TimeSpan.FromMilliseconds(650) &&
                finalPosition < TimeSpan.FromSeconds(1), "Latest overlapping native seek and resumed clock");
            Check("overlapping-seek-retains-final-target", true, player.PlaybackSession.Position);

            await WaitForAsync(() => Volatile.Read(ref _nativeEnds) > 0, "Native finite media end");
            seeks = _first.SeekCalls;
            nativeSeeks = Volatile.Read(ref _nativeSeekCompletions);
            _media.Seek(TimeSpan.Zero, resumePlayback: true);
            await WaitForAsync(() => _first.SeekCalls > seeks &&
                Volatile.Read(ref _nativeSeekCompletions) > nativeSeeks &&
                player.PlaybackSession.Position is var replayPosition && replayPosition >= TimeSpan.FromMilliseconds(100) &&
                replayPosition < TimeSpan.FromSeconds(1), "Native replay after end of stream");
            Check("replay-after-end", true, player.PlaybackSession.Position);

            await VerifyDepartureReplayAsync(player, false);
            await VerifyDepartureReplayAsync(player, true);

            StopObservingPlayback();
            await OpenAsync(_second);
            var replacement = _media.Player ?? throw new InvalidOperationException("Replacement native player was not adopted.");
            await WaitForAsync(() => _second.VideoReads > 0 && _second.AudioReads > 0 &&
                replacement.PlaybackSession.NaturalDuration > TimeSpan.Zero, "Replacement media opening");
            Check("replacement-retired-first", !ReferenceEquals(player, replacement) && _first.DisposeCalls == 1,
                replacement.PlaybackSession.Position);
            var retiredReads = _first.VideoReads + _first.AudioReads;
            _media.Play();
            await WaitForAsync(() => replacement.PlaybackSession.Position >= TimeSpan.FromMilliseconds(150), "Replacement native playback");
            Check("retired-source-stays-idle", _first.VideoReads + _first.AudioReads == retiredReads && _first.LateCalls == 0,
                replacement.PlaybackSession.Position);
            await _media.ClearAsync();
            Check("clear-drained-second", _second.DisposeCalls == 1 && _second.LateCalls == 0 && _media.Player is null, TimeSpan.Zero);
            _completed = true;
            _state.Text = "Decoded native media probe passed; closing.";
        }
        catch (Exception error)
        {
            if (_startupProfile is not null) CaptureStartupSnapshot("failure-before-retirement");
            ReportFailure(error);
        }
    }

    /// <summary>Requires stopped hidden playback and explicit replay of the same source after its pane returns.</summary>
    /// <param name="player">The retained player whose source must remain owned throughout both transitions.</param>
    /// <param name="duringSeek">Whether departure immediately supersedes a seek with pending resume intent.</param>
    /// <returns>Completion of the bounded native departure, return and replay checks.</returns>
    private async Task VerifyDepartureReplayAsync(MediaPlayer player, bool duringSeek)
    {
        var prefix = duringSeek ? "pending-seek-departure" : "departure";
        if (duringSeek) _media.Seek(TimeSpan.FromSeconds(2), resumePlayback: true);
        _preview.Visibility = Visibility.Collapsed;
        await WaitForAsync(() => !_preview.IsPresentationActive &&
            player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            player.PlaybackSession.Position == TimeSpan.Zero, "Pane departure stops and resets native playback");
        _media.Play();
        await Task.Delay(150, _shutdown.Token);
        Check(prefix + "-rejects-hidden-play", player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            player.PlaybackSession.Position == TimeSpan.Zero, player.PlaybackSession.Position);

        _preview.Visibility = Visibility.Visible;
        await WaitForAsync(() => _preview.IsPresentationActive, "Retained preview presentation restored");
        await Task.Delay(150, _shutdown.Token);
        Check(duringSeek ? "departure-cancels-pending-resume" : "departure-return-stays-stopped",
            player.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            player.PlaybackSession.Position == TimeSpan.Zero, player.PlaybackSession.Position);
        _media.Play();
        await WaitForAsync(() => player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing &&
            player.PlaybackSession.Position >= TimeSpan.FromMilliseconds(100) &&
            player.PlaybackSession.Position < TimeSpan.FromSeconds(1), "Explicit replay after retained pane returns");
        Check(prefix + "-retained-source-replay", ReferenceEquals(player, _media.Player) && _first.DisposeCalls == 0,
            player.PlaybackSession.Position);
    }

    /// <summary>Transfers a bounded decoded session through the production prepared-input factory and native playback owner.</summary>
    /// <param name="decoder">The synthetic adapter owned only after successful preparation.</param>
    /// <returns>Completion of native player adoption.</returns>
    private Task OpenAsync(DecodedMediaProbeDecoder decoder) => _media.ReplaceAsync(async token =>
    {
        token.ThrowIfCancellationRequested();
        var session = new DecodedMediaSession(decoder, new DecodedMediaSessionLimits
        {
            MaximumVideoSampleBytes = 64 * 48 * 4, MaximumAudioFrames = 2048,
            MaximumAudioSampleBytes = 2048 * decoder.Channels * sizeof(float), MaximumRetainedVideoSamples = 2,
            MaximumRetainedAudioSamples = 2
        });
        PreparedMediaInput? input = null;
        try
        {
            input = PreparedMediaInput.FromDecoded(session, maximumBufferedSamples: 6, maximumBufferedBytes: 256 * 1024);
            if (_startupProfile is not null)
            {
                _observedBridge = input.DecodedStream ?? throw new InvalidOperationException("Probe input has no decoded bridge.");
                _observedStream = ReadField<MediaStreamSource>(_observedBridge, "_stream");
                _observedStream.SampleRequested += OnNativeSampleRequested;
            }
            return input;
        }
        catch
        {
            StopObservingSamples();
            if (input is not null) await input.DisposeAsync();
            else await session.DisposeAsync();
            throw;
        }
    }, cancellationToken: _shutdown.Token);

    /// <summary>Counts native demand without obtaining deferrals, supplying samples or altering request state.</summary>
    /// <param name="sender">The existing decoded source.</param>
    /// <param name="args">The native sample request observed after the production handler.</param>
    private void OnNativeSampleRequested(MediaStreamSource sender, MediaStreamSourceSampleRequestedEventArgs args)
    {
        if (args.Request.StreamDescriptor is AudioStreamDescriptor) Interlocked.Increment(ref _audioSampleRequests);
        else if (args.Request.StreamDescriptor is VideoStreamDescriptor) Interlocked.Increment(ref _videoSampleRequests);
    }

    /// <summary>Copies bounded private diagnostics without changing playback or capacity; failures cannot replace the original result.</summary>
    /// <param name="reason">Whether native playback advanced or a bounded check failed.</param>
    private void CaptureStartupSnapshot(string reason)
    {
        _startupSnapshot = new JsonObject { ["reason"] = reason, ["observationComplete"] = false,
            ["atomicAcrossComponents"] = false,
            ["audioSampleRequests"] = Volatile.Read(ref _audioSampleRequests),
            ["videoSampleRequests"] = Volatile.Read(ref _videoSampleRequests),
            ["decoderAudioReads"] = _first.AudioReads, ["decoderVideoReads"] = _first.VideoReads };
        try
        {
            var player = _media.Player;
            _startupSnapshot["nativeState"] = player?.PlaybackSession.PlaybackState.ToString();
            _startupSnapshot["realTimePlayback"] = player?.RealTimePlayback;
            _startupSnapshot["presentationActive"] = _preview.IsPresentationActive;
            _startupSnapshot["nativePositionTicks"] = player?.PlaybackSession.Position.Ticks;
            if (_observedBridge is not { } bridge || _observedStream is not { } stream) return;
            _startupSnapshot["bufferTimeTicks"] = stream.BufferTime.Ticks;
            _startupSnapshot["canSeek"] = stream.CanSeek;
            var audioBudget = ReadField<NativeMediaBufferBudget?>(bridge, "_audioBudget");
            var videoBudget = ReadField<NativeMediaBufferBudget?>(bridge, "_videoBudget");
            KeyValuePair<MediaStreamSample, NativeMediaBufferReservation>[] submitted;
            lock (ReadField<object>(bridge, "_gate"))
            {
                submitted = ReadField<Dictionary<MediaStreamSample, NativeMediaBufferReservation>>(bridge, "_submitted")
                    .Take(16).ToArray();
                _startupSnapshot["pendingRequests"] = ReadField<HashSet<NativeDecodedMediaRequest>>(bridge, "_requests").Count;
                _startupSnapshot["lastAudioEndTicks"] = ReadField<TimeSpan?>(bridge, "_lastAudioEnd")?.Ticks;
                _startupSnapshot["lastVideoEndTicks"] = ReadField<TimeSpan?>(bridge, "_lastVideoEnd")?.Ticks;
            }
            _startupSnapshot["audioBudget"] = SnapshotBudget(audioBudget);
            _startupSnapshot["videoBudget"] = SnapshotBudget(videoBudget);
            var samples = new JsonArray();
            foreach (var (sample, reservation) in submitted)
            {
                try
                {
                    var budget = ReadField<NativeMediaBufferBudget?>(reservation, "_budget");
                    samples.Add(new JsonObject
                    {
                        ["kind"] = budget is null ? "released-during-snapshot" :
                            ReferenceEquals(budget, audioBudget) ? "audio" : "video",
                        ["timestampTicks"] = sample.Timestamp.Ticks, ["durationTicks"] = sample.Duration.Ticks,
                        ["bufferBytes"] = sample.Buffer?.Length
                    });
                }
                catch (Exception error) { samples.Add(new JsonObject { ["observationError"] = error.Message }); }
            }
            _startupSnapshot["submittedSamples"] = samples;
            _startupSnapshot["observationComplete"] = !samples.OfType<JsonObject>().Any(sample => sample.ContainsKey("observationError"));
        }
        catch (Exception error) { _startupSnapshot["observationError"] = error.ToString(); }
    }

    /// <summary>Reads one budget under its own lock without nesting it with the source lock.</summary>
    /// <param name="budget">The actual production budget; no allowance is changed.</param>
    /// <returns>The current sample and byte reservations and configured bounds.</returns>
    private static JsonObject? SnapshotBudget(NativeMediaBufferBudget? budget)
    {
        if (budget is null) return null;
        lock (ReadField<object>(budget, "_gate"))
            return new JsonObject { ["samples"] = ReadField<int>(budget, "_samples"),
                ["bytes"] = ReadField<long>(budget, "_bytes"),
                ["maximumSamples"] = ReadField<int>(budget, "_maximumSamples"),
                ["maximumBytes"] = ReadField<long>(budget, "_maximumBytes") };
    }

    /// <summary>Reads an existing implementation field for this diagnostic probe only.</summary>
    /// <typeparam name="T">The field's declared value type.</typeparam>
    /// <param name="owner">The production object being observed.</param>
    /// <param name="name">The exact existing private field name.</param>
    /// <returns>The current field value.</returns>
    private static T ReadField<T>(object owner, string name) =>
        (T)(owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(owner.GetType().FullName, name)).GetValue(owner)!;

    /// <summary>Detaches read-only sample observation before the production input retires.</summary>
    private void StopObservingSamples()
    {
        if (_observedStream is { } stream) stream.SampleRequested -= OnNativeSampleRequested;
        _observedStream = null;
        _observedBridge = null;
    }

    /// <summary>Polls real native observations with a bounded deadline while allowing the dispatcher and native player to run.</summary>
    /// <param name="ready">Read-only actual state predicate.</param>
    /// <param name="description">The required state retained in timeout evidence.</param>
    /// <returns>Completion when the state is observed, or the actual timeout/cancellation/failure.</returns>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        var elapsed = Stopwatch.StartNew();
        while (!ready())
        {
            if (_failures.Count != 0) throw new InvalidOperationException(_failures[^1]);
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10))
            {
                var player = _media.Player;
                throw new TimeoutException($"{description}; state={player?.PlaybackSession.PlaybackState}, " +
                    $"position={player?.PlaybackSession.Position}, firstVideo={_first.VideoReads}, " +
                    $"firstAudio={_first.AudioReads}, firstSeeks={_first.SeekCalls}, " +
                    $"nativeSeekCompletions={Volatile.Read(ref _nativeSeekCompletions)}.");
            }
            await Task.Delay(25, _shutdown.Token);
        }
    }

    /// <summary>Records each actual native check and prevents a failed assertion from reaching accepted completion.</summary>
    /// <param name="name">Stable invariant check identifier.</param>
    /// <param name="passed">The observed condition.</param>
    /// <param name="position">The native playback clock position observed with the condition.</param>
    private void Check(string name, bool passed, TimeSpan position)
    {
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = passed, ["nativePositionTicks"] = position.Ticks });
        if (!passed) throw new InvalidOperationException("Decoded media probe failed: " + name);
    }

    /// <summary>Retains actual native playback failures on the preview's dispatcher.</summary>
    /// <param name="sender">The existing shared native playback owner.</param>
    /// <param name="message">The original native failure description.</param>
    private void OnMediaFailed(object? sender, string message) => ReportFailure(new InvalidOperationException(message));

    /// <summary>Counts native completion separately from the decoder accepting a new seek target.</summary>
    /// <param name="sender">The native session used by the first decoded input.</param>
    /// <param name="args">The native completion notification.</param>
    private void OnNativeSeekCompleted(MediaPlaybackSession sender, object args) =>
        Interlocked.Increment(ref _nativeSeekCompletions);

    /// <summary>Records the actual native end event before checking that the same owned source can replay.</summary>
    /// <param name="sender">The first source's native player.</param>
    /// <param name="args">The native end notification.</param>
    private void OnNativeEnded(MediaPlayer sender, object args) => Interlocked.Increment(ref _nativeEnds);

    /// <summary>Detaches completion observation before the corresponding native player retires.</summary>
    private void StopObservingPlayback()
    {
        if (_observedPlayback is not { } session) return;
        _observedPlayback = null;
        session.SeekCompleted -= OnNativeSeekCompleted;
        if (_observedPlayer is { } player) player.MediaEnded -= OnNativeEnded;
        _observedPlayer = null;
    }

    /// <summary>Records a failed check or cleanup operation without suppressing it from final evidence.</summary>
    /// <param name="error">The actual observed exception.</param>
    private void ReportFailure(Exception error)
    {
        _failures.Add(error.ToString());
        _state.Text = error.Message;
    }

    /// <summary>Cancels active observations and drains the native owner before retiring its mounted preview.</summary>
    /// <returns>Completion of production player, bridge, decoder and control retirement.</returns>
    private async Task ReleaseOwnersAsync()
    {
        _shutdown.Cancel();
        if (_run is not null) await _run;
        StopObservingPlayback();
        StopObservingSamples();
        await _media.DisposeAsync();
        _media.Failed -= OnMediaFailed;
        _preview.Dispose();
        _shutdown.Dispose();
        _released = true;
    }

    /// <summary>Writes final observations only after the native window has actually closed.</summary>
    /// <param name="sender">This probe's own window.</param>
    /// <param name="args">The actual native closure notification.</param>
    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        Trace.Listeners.Remove(_diagnostics);
        _diagnostics.Dispose();
        var failures = new JsonArray();
        foreach (var failure in _failures) failures.Add(failure);
        var report = new JsonObject
        {
            ["probe"] = "decoded-native-media", ["completed"] = _completed, ["released"] = _released,
            ["scope"] = _startupProfile is null ? "complete-lifecycle" : "startup-only",
            ["startupProfile"] = _startupProfile, ["startupSnapshot"] = _startupSnapshot,
            ["windowClosed"] = true, ["passed"] = _completed && _released && _failures.Count == 0,
            ["nativeSeekCompletions"] = Volatile.Read(ref _nativeSeekCompletions),
            ["nativeEndEvents"] = Volatile.Read(ref _nativeEnds),
            ["checks"] = _checks, ["firstDecoder"] = _first.Snapshot(), ["replacementDecoder"] = _second.Snapshot(),
            ["failures"] = failures,
            ["remainingGaps"] = new JsonArray("Rendered pixel readback", "Measured audio/video synchronization precision",
                "Native failure injection", "Game codec and private-corpus parity")
        };
        File.WriteAllText(_reportPath, report.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Uses the same mounted window cleanup when the gallery application explicitly retires this probe.</summary>
    /// <returns>The production window lifetime's existing shutdown operation.</returns>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
