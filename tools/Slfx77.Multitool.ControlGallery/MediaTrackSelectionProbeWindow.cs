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
    private readonly JsonObject _fallbackObservation = new();
    private readonly JsonArray _waveformObservations = [];
    private readonly object _waveformGate = new();
    private readonly List<MediaTrackSelectionProbeDecoder> _waveformDecoders = new(8);
    private int _waveformFactoryCalls;
    private IAsyncDisposable? _nativePcmDiagnosticOwner;
    private NativeMediaProbeDecoderProvider? _nativeProvider;
    private NativeMediaProbeInputOwner? _nativeOwner;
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
            await CheckNativeFallbackAsync();
            await CheckDecodedAsync();
            await _media.ClearAsync();
            Check("all-inputs-drained", _media.Player is null && _decoder is { DisposeCalls: 1, LateCalls: 0 });
            Check("independent-timeline-owner-drained", _timelineDecoder is { DisposeCalls: 1, LateCalls: 0 } &&
                Volatile.Read(ref _timelineFactoryCalls) == 1 && Volatile.Read(ref _timelineDecoderOpenCalls) == 1);
            Check("independent-waveform-owners-drained", WaveformDecoders().Length >= 2 &&
                WaveformDecoders().All(item => item is { DisposeCalls: 1, LateCalls: 0, VideoReads: 0 }));
            using (File.Open(_nativePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            using (File.Open(_decodedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            Check("fixture-files-released", true);
            _completed = true;
            _state.Text = "Native track selection probe passed; closing.";
        }
        catch (Exception error) { ReportFailure(error); }
    }

    /// <summary>Preserves actual Windows-selected French audio and alternate video through injected codec failure.</summary>
    /// <remarks>Only error delivery is injected. Windows opening, FFmpeg replacement, independent waveform generation,
    /// seeking, source ownership and shutdown use their production paths over the unchanged native fixture.</remarks>
    private async Task CheckNativeFallbackAsync()
    {
        var original = _media.Player ?? throw new InvalidOperationException("The native fallback fixture is not open.");
        var provider = _nativeProvider ?? throw new InvalidOperationException("The native fallback provider is unavailable.");
        var owner = _nativeOwner ?? throw new InvalidOperationException("The native fallback input owner is unavailable.");
        var nativeTracks = _media.Tracks.ToArray();
        var french = nativeTracks.Single(track => track.Kind == DecodedMediaKind.Audio && track.Language == "fr");
        var previousWaveform = _media.TrackSelection.AudioTrackId == french.Id ? null : _preview.AudioWaveform.Envelope;
        var initialSelection = _media.TrackSelection;
        var rejected = false;
        try { await _media.SelectTracksAsync(new DecodedMediaTrackSelection(null, french.Id)); }
        catch (NotSupportedException) { rejected = true; }
        Check("native-video-disable-refused-before-mutation", rejected && ReferenceEquals(original, _media.Player) &&
            _media.TrackSelection == initialSelection);
        var video = nativeTracks.Single(track => track.Kind == DecodedMediaKind.Video && track.Id != initialSelection.VideoTrackId);
        await _media.SelectTracksAsync(new DecodedMediaTrackSelection(video.Id, french.Id));
        var nativeWaveform = await WaitForFinalWaveformAsync(previousWaveform, "Native French waveform before fallback");
        CheckNativeWaveform("fallback-native-french-waveform", nativeWaveform, -0.136357f, 0.136061f);
        _media.Pause();
        _media.Seek(TimeSpan.FromSeconds(1));
        await WaitForAsync(() => original.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            Math.Abs((original.PlaybackSession.Position - TimeSpan.FromSeconds(1)).TotalMilliseconds) <= 30,
            "Paused native French seek before fallback");
        var position = original.PlaybackSession.Position;
        Check("fallback-windows-first-selected-audio-and-video", provider.Calls == 0 && owner.Disposals == 0 &&
            _media.TrackSelection == new DecodedMediaTrackSelection(video.Id, french.Id));
        var unsupported = NativeMediaUnsupportedException.TryCreate(4,
            new NativeMediaProbeFailure("Opt-in injected missing codec.", unchecked((int)0xC00D5212)),
            "Opt-in injected late native codec failure after successful Windows multitrack playback.")
            ?? throw new InvalidOperationException("The structured missing-codec injection was not classified.");
        _fallbackObservation["injectedFailureType"] = nameof(NativeMediaUnsupportedException);
        _fallbackObservation["delivery"] = "reflection:NativeMediaSession.HandleMediaFailure after real Windows opening";
        _fallbackObservation["realNativeFailureObserved"] = false;
        _fallbackObservation["nativeSelectedId"] = french.Id;
        _fallbackObservation["nativeSelectedLanguage"] = french.Language;
        _fallbackObservation["nativeSelectedVideoId"] = video.Id;
        _fallbackObservation["nativeSelectedVideoWidth"] = video.Video!.StoredWidth;
        _fallbackObservation["nativeSelectedVideoHeight"] = video.Video.StoredHeight;
        _fallbackObservation["nativePositionTicks"] = position.Ticks;
        NativeMediaLateFallbackProbe.Inject(_media, original, unsupported);
        NativeMediaLateFallbackProbe.Inject(_media, original, unsupported);
        await WaitForAsync(() => _media.Player is { } replacement && !ReferenceEquals(original, replacement) &&
            replacement.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            Math.Abs((replacement.PlaybackSession.Position - position).TotalMilliseconds) <= 30,
            "Decoded fallback restored paused native position");
        var decodedPlayer = _media.Player!;
        var selected = _media.Tracks.Single(track => track.Id == _media.TrackSelection.AudioTrackId);
        var selectedVideo = _media.Tracks.Single(track => track.Id == _media.TrackSelection.VideoTrackId);
        Check("fallback-retains-french-and-alternate-video", selected.Kind == DecodedMediaKind.Audio &&
            selected.IsSupported && selected.Language == "fra" && selectedVideo.Kind == DecodedMediaKind.Video &&
            selectedVideo.IsSupported && selectedVideo.Video!.StoredWidth == video.Video.StoredWidth &&
            selectedVideo.Video.StoredHeight == video.Video.StoredHeight && !_preview.IsAudioOnly);
        Check("fallback-replaces-native-occurrence-identities", !_media.Tracks.Any(track =>
            nativeTracks.Any(native => native.Id == track.Id)) && selected.Id != french.Id);
        var decodedWaveform = await WaitForFinalWaveformAsync(nativeWaveform, "Independent fallback French waveform");
        CheckNativeWaveform("fallback-decoded-french-waveform", decodedWaveform, -0.136357f, 0.136061f);
        Check("fallback-waveform-retains-paused-playback", provider.Calls >= 2 && owner.Disposals == 0 &&
            ReferenceEquals(decodedPlayer, _media.Player) && _media.TrackSelection == new DecodedMediaTrackSelection(selectedVideo.Id, selected.Id) &&
            decodedPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            Math.Abs((decodedPlayer.PlaybackSession.Position - position).TotalMilliseconds) <= 30);
        _fallbackObservation["decodedSelectedId"] = selected.Id;
        _fallbackObservation["decodedSelectedLanguage"] = selected.Language;
        _fallbackObservation["decodedSelectedVideoId"] = selectedVideo.Id;
        _fallbackObservation["decodedSelectedVideoWidth"] = selectedVideo.Video!.StoredWidth;
        _fallbackObservation["decodedSelectedVideoHeight"] = selectedVideo.Video.StoredHeight;
        _fallbackObservation["decodedPositionTicks"] = decodedPlayer.PlaybackSession.Position.Ticks;
        _fallbackObservation["decodedState"] = decodedPlayer.PlaybackSession.PlaybackState.ToString();
        _fallbackObservation["providerCallsAfterWaveform"] = provider.Calls;
        var providerCalls = provider.Calls;
        NativeMediaLateFallbackProbe.Inject(_media, original, unsupported);
        NativeMediaLateFallbackProbe.Inject(_media, original,
            new IOException("Opt-in stale operational error from the retired native fixture player."));
        await Task.Delay(250, _shutdown.Token);
        Check("fallback-stale-errors-do-not-republish", _failures.Count == 0 && provider.Calls == providerCalls &&
            ReferenceEquals(decodedPlayer, _media.Player) && _media.TrackSelection == new DecodedMediaTrackSelection(selectedVideo.Id, selected.Id));
        await _media.ClearAsync();
        Check("fallback-input-owner-released-once", owner.Disposals == 1 && _media.Player is null);
        using (File.Open(_nativePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        Check("fallback-input-reopens-exclusively", true);
        _fallbackObservation["inputOwnerDisposals"] = owner.Disposals;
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
        var english = tracks.Single(track => track.Kind == DecodedMediaKind.Audio && track.NativeId == "1" && track.Language == "en");
        var french = tracks.Single(track => track.Kind == DecodedMediaKind.Audio && track.NativeId == "0" && track.Language == "fr");
        AudioWaveformEnvelope? beforeEnglish = null;
        if (oldSelection.AudioTrackId != english.Id)
        {
            beforeEnglish = _preview.AudioWaveform.Envelope;
            await _media.SelectTracksAsync(new DecodedMediaTrackSelection(oldSelection.VideoTrackId, english.Id));
            oldSelection = _media.TrackSelection;
        }
        Check("native-audio-identities-match-fixture", oldSelection.AudioTrackId == english.Id);
        _nativePcmDiagnosticOwner = new MediaInputOwner(File.Open(_nativePath, FileMode.Open, FileAccess.Read, FileShare.Read));
        try
        {
            _nativePcmDiagnosticOwner = await NativeFilePcmSource.OpenAsync(_nativePath, english, tracks, _nativePcmDiagnosticOwner, _shutdown.Token);
            await _nativePcmDiagnosticOwner.DisposeAsync();
            _nativePcmDiagnosticOwner = null;
        }
        catch (Exception failure)
        {
            if (failure.Data["NativeFilePcmSource.Retirement"] is IAsyncDisposable retained)
                _nativePcmDiagnosticOwner = retained;
            var descriptors = new JsonArray();
            if (failure.Data["NativeFilePcmSource.SourceTracks"] is IEnumerable<NativeFilePcmTrack> sourceTracks)
                foreach (var descriptor in sourceTracks.Take(32)) descriptors.Add(JsonSerializer.SerializeToNode(descriptor));
            _waveformObservations.Add(new JsonObject
            {
                ["nativePcmSelectedId"] = english.NativeId, ["nativePcmSelectedLanguage"] = english.Language,
                ["nativePcmSourceTracks"] = descriptors, ["nativePcmError"] = failure.Message[..Math.Min(failure.Message.Length, 2048)]
            });
            throw;
        }
        var originalWaveform = await WaitForFinalWaveformAsync(beforeEnglish, "Original native AAC waveform");
        CheckNativeWaveform("native-original-waveform", originalWaveform, -0.209832f, 0.211820f);
        var selected = new DecodedMediaTrackSelection(
            tracks.Single(track => track.Kind == DecodedMediaKind.Video && track.Id != oldSelection.VideoTrackId).Id,
            french.Id);
        var player = _media.Player;
        await _media.SelectTracksAsync(selected);
        Check("native-selection-retains-player", ReferenceEquals(player, _media.Player) && _media.TrackSelection == selected);
        var selectedWaveform = await WaitForFinalWaveformAsync(originalWaveform, "Changed native AAC waveform");
        CheckNativeWaveform("native-selected-waveform", selectedWaveform, -0.136357f, 0.136061f);
        var peakDifference = PeakDifference(originalWaveform, selectedWaveform);
        Check("native-waveform-changes-with-retained-player", ReferenceEquals(player, _media.Player) &&
            _media.TrackSelection.AudioTrackId == french.Id && peakDifference > 0.000001f);
        _waveformObservations.Add(new JsonObject { ["nativePeakDifference"] = peakDifference });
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
                    maximumBufferedBytes: 1024 * 1024, presentationScale: 16).WithTimelineSource(OpenTimelineAsync)
                    .WithDecodedWaveformSource(OpenWaveformAsync);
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
        var defaultWaveform = await WaitForFinalWaveformAsync(null, "Default decoded stereo waveform");
        await WaitForAsync(() => WaveformDecoders().Length > 0 && WaveformDecoders().All(item => item.DisposeCalls == 1),
            "Default waveform decoder retirement");
        CheckDecodedWaveform("decoded-default-waveform", defaultWaveform, stereo: true);
        Check("decoded-waveform-is-independent", decoder is { DisposeCalls: 0, LateCalls: 0 } && decoder.Description.Duration is null &&
            _media.TrackSelection == new DecodedMediaTrackSelection("stream:2", "stream:3") &&
            WaveformDecoders().All(item => !ReferenceEquals(item, decoder) && !ReferenceEquals(item, _timelineDecoder) &&
                item is { VideoReads: 0, AudioReads: > 0, DisposeCalls: 1, LateCalls: 0 }));
        var alternate = new DecodedMediaTrackSelection("stream:0", "stream:1");
        await _media.SelectTracksAsync(alternate);
        await WaitForAsync(() => _media.Player is { } replacement && replacement.PlaybackSession.PlaybackState == MediaPlaybackState.Paused &&
            replacement.PlaybackSession.Position >= oldPosition - TimeSpan.FromMilliseconds(30), "Replacement bridge restored position");
        Check("decoded-selection-retains-owner", decoder.DisposeCalls == 0 && decoder.LateCalls == 0 &&
            !ReferenceEquals(originalPlayer, _media.Player) && _media.TrackSelection == alternate);
        Check("decoded-clock-origin-stable", decoder.Description.TimelineOrigin == TimeSpan.FromSeconds(2));
        var alternateWaveform = await WaitForFinalWaveformAsync(defaultWaveform, "Alternate decoded mono waveform");
        await WaitForAsync(() => WaveformDecoders().All(item => item.DisposeCalls == 1), "Alternate waveform decoder retirement");
        CheckDecodedWaveform("decoded-alternate-waveform", alternateWaveform, stereo: false);
        Check("decoded-waveform-replaced-with-original-owner", !ReferenceEquals(defaultWaveform, alternateWaveform) &&
            decoder is { DisposeCalls: 0, LateCalls: 0 } && decoder.Description.Duration is null && WaveformDecoders().Length >= 2);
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

    /// <summary>Opens one separately owned real waveform decoder without reading any active playback or timeline cursor.</summary>
    private async ValueTask<IDecodedMediaSession> OpenWaveformAsync(CancellationToken token)
    {
        if (Interlocked.Increment(ref _waveformFactoryCalls) > 8)
            throw new InvalidOperationException("The bounded waveform fixture exceeded eight independent openings.");
        var actual = await CreateDecodedProvider().TryOpenAsync(
            new MediaDecoderInput(_decodedPath, Path.GetFileName(_decodedPath)), token).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The independent waveform decoder did not admit the unchanged fixture.");
        var observed = new MediaTrackSelectionProbeDecoder(actual);
        lock (_waveformGate) _waveformDecoders.Add(observed);
        try { return new DecodedMediaSession(observed); }
        catch (Exception failure)
        {
            try { await observed.DisposeAsync().ConfigureAwait(false); }
            catch (Exception cleanup)
            {
                failure.Data[DecodedMediaProviderChain.RetirementDataKey] = observed;
                failure.Data[DecodedMediaProviderChain.CleanupFailureDataKey] = cleanup;
            }
            throw;
        }
    }

    /// <summary>Copies the at-most-eight observed owners so decoder callbacks cannot mutate an enumerated collection.</summary>
    private MediaTrackSelectionProbeDecoder[] WaveformDecoders()
    {
        lock (_waveformGate) return _waveformDecoders.ToArray();
    }

    /// <summary>Waits for a newly published actual final envelope without substituting a decoded duration or peak estimate.</summary>
    private async Task<AudioWaveformEnvelope> WaitForFinalWaveformAsync(AudioWaveformEnvelope? previous, string description)
    {
        try
        {
            await WaitForAsync(() => _preview.AudioWaveform.Envelope is { IsFinal: true } current &&
                !ReferenceEquals(current, previous), description);
        }
        catch
        {
            var captions = (_preview.AudioWaveform.Content as StackPanel)?.Children.OfType<Grid>().LastOrDefault();
            var status = captions?.Children.OfType<TextBlock>().FirstOrDefault()?.Text ?? "Unavailable";
            var current = _preview.AudioWaveform.Envelope;
            _waveformObservations.Add(new JsonObject
            {
                ["waitingFor"] = description, ["status"] = status[..Math.Min(status.Length, 1024)],
                ["audioTrackId"] = _media.TrackSelection.AudioTrackId, ["isFinal"] = current?.IsFinal,
                ["sampleRate"] = current?.SampleRate, ["processedFrames"] = current?.ProcessedFrames
            });
            throw;
        }
        return _preview.AudioWaveform.Envelope!;
    }

    /// <summary>Checks unchanged four-second mono AAC against independently measured FFmpeg PCM peaks.</summary>
    /// <remarks>Lossy AAC contains onset overshoot above the input sine amplitude. Reference astats values
    /// are recorded in WaveformTracksReference01; 0.001 tolerance permits decoder rounding without accepting the other track.</remarks>
    private void CheckNativeWaveform(string name, AudioWaveformEnvelope envelope, float expectedMinimum, float expectedMaximum)
    {
        RecordWaveform(name, envelope);
        var peaks = PeakBounds(envelope, 0);
        Check(name, envelope is { IsFinal: true, SampleRate: 16000, Channels: 1, ProcessedFrames: 64000,
            NonFiniteSamples: 0, ClippedSamples: 0 } && Math.Abs(peaks.Minimum - expectedMinimum) < 0.001f &&
            Math.Abs(peaks.Maximum - expectedMaximum) < 0.001f);
    }

    /// <summary>Checks exact source-time silence, final duration and independent signed PCM channels for the offset Matroska.</summary>
    private void CheckDecodedWaveform(string name, AudioWaveformEnvelope envelope, bool stereo)
    {
        RecordWaveform(name, envelope);
        var first = PeakBounds(envelope, 0);
        var second = envelope.Channels > 1 ? PeakBounds(envelope, 1) : (Minimum: 0f, Maximum: 0f);
        var amplitudes = stereo
            ? first.Minimum == -0.5f && first.Maximum == 0 && second.Minimum == 0 && second.Maximum == 0.5f
            : first.Minimum == 0 && first.Maximum == 0.25f;
        Check(name, envelope is { IsFinal: true, SampleRate: 8000, DeclaredFrameCount: null, NonFiniteSamples: 0, ClippedSamples: 0 } &&
            envelope.Channels == (stereo ? 2 : 1) && envelope.ProcessedFrames == (stereo ? 6000 : 4000) && amplitudes);
    }

    /// <summary>Records bounded per-channel evidence before assertions so a native mismatch remains diagnosable.</summary>
    private void RecordWaveform(string name, AudioWaveformEnvelope envelope)
    {
        var channels = new JsonArray();
        for (var channel = 0; channel < envelope.Channels; channel++)
        {
            var peaks = PeakBounds(envelope, channel);
            channels.Add(new JsonObject { ["channel"] = channel, ["minimum"] = peaks.Minimum, ["maximum"] = peaks.Maximum });
        }
        _waveformObservations.Add(new JsonObject
        {
            ["name"] = name, ["audioTrackId"] = _media.TrackSelection.AudioTrackId, ["isFinal"] = envelope.IsFinal,
            ["sampleRate"] = envelope.SampleRate, ["channels"] = envelope.Channels, ["processedFrames"] = envelope.ProcessedFrames,
            ["declaredFrames"] = envelope.DeclaredFrameCount, ["durationTicks"] = MediaSampleTime.FromFrames(envelope.ProcessedFrames, envelope.SampleRate).Ticks,
            ["framesPerBin"] = envelope.FramesPerBin, ["bins"] = envelope.BinCount, ["peaks"] = channels
        });
    }

    /// <summary>Finds actual channel extrema without retaining or copying the bounded peak history.</summary>
    private static (float Minimum, float Maximum) PeakBounds(AudioWaveformEnvelope envelope, int channel)
    {
        if (envelope.BinCount == 0) return (0, 0);
        var bounds = envelope.GetPeak(0, channel);
        var minimum = bounds.Minimum;
        var maximum = bounds.Maximum;
        for (var bin = 1; bin < envelope.BinCount; bin++)
        {
            var peak = envelope.GetPeak(bin, channel);
            minimum = Math.Min(minimum, peak.Minimum);
            maximum = Math.Max(maximum, peak.Maximum);
        }
        return (minimum, maximum);
    }

    /// <summary>Compares actual corresponding mono peaks to reject a stale waveform reused for the other sine track.</summary>
    private static float PeakDifference(AudioWaveformEnvelope first, AudioWaveformEnvelope second)
    {
        if (first.BinCount != second.BinCount || first.FramesPerBin != second.FramesPerBin)
            throw new InvalidDataException("Equivalent native waveform layouts did not preserve their frame bins.");
        var difference = 0f;
        for (var bin = 0; bin < first.BinCount; bin++)
        {
            var left = first.GetPeak(bin, 0);
            var right = second.GetPeak(bin, 0);
            difference = Math.Max(difference, Math.Max(Math.Abs(left.Minimum - right.Minimum), Math.Abs(left.Maximum - right.Maximum)));
        }
        return difference;
    }

    /// <summary>Holds the real fixture against mutation while the Windows-first owner retains native playback and independent scans.</summary>
    private Task OpenNativeAsync() => _media.ReplaceAsync(async token =>
    {
        token.ThrowIfCancellationRequested();
        _nativeProvider = new NativeMediaProbeDecoderProvider(CreateDecodedProvider());
        var providers = new DecodedMediaProviderChain([_nativeProvider]);
        _nativeOwner = new NativeMediaProbeInputOwner(_nativePath);
        var owner = new MediaInputOwner(_nativeOwner);
        return await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(_nativePath, Path.GetFileName(_nativePath)),
            owner, providers, token);
    }, cancellationToken: _shutdown.Token);

    /// <summary>Polls actual native observations with an independent bounded deadline and no presentation-time advancement.</summary>
    /// <param name="ready">The read-only state predicate.</param><param name="description">The expected native state.</param>
    private async Task WaitForAsync(Func<bool> ready, string description)
    {
        RecordProgress("Waiting: " + description);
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
        RecordProgress($"Check: {name} = {passed}");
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
        RecordProgress("Failure: " + error);
        _failures.Add(error.ToString());
        _state.Text = error.Message;
    }

    /// <summary>Retains the last bounded probe stage even if native work prevents normal shutdown and final reporting.</summary>
    /// <param name="message">A check, wait or failure description; individual entries are bounded to 4096 characters.</param>
    private void RecordProgress(string message) => File.AppendAllText(_reportPath + ".progress.txt",
        $"{DateTimeOffset.UtcNow:O} {message[..Math.Min(message.Length, 4096)]}{Environment.NewLine}");

    /// <summary>Cancels deferred work and drains all production native owners before closing their mounted controls.</summary>
    private async Task ReleaseOwnersAsync()
    {
        _shutdown.Cancel();
        _decodedLifetime?.Cancel();
        _decoder?.ReleaseBlockedSeek();
        if (_run is not null) await _run;
        if (_nativePcmDiagnosticOwner is { } diagnostic)
        {
            await diagnostic.DisposeAsync();
            _nativePcmDiagnosticOwner = null;
        }
        await _media.DisposeAsync();
        if (WaveformDecoders().Any(item => item is not { DisposeCalls: 1, LateCalls: 0, VideoReads: 0 }))
            ReportFailure(new InvalidOperationException("Waveform ownership or read isolation failed during native shutdown."));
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
        var waveformOwners = new JsonArray();
        foreach (var decoder in WaveformDecoders())
            waveformOwners.Add(new JsonObject
            {
                ["audioTrackId"] = decoder.Selection.AudioTrackId, ["videoTrackId"] = decoder.Selection.VideoTrackId,
                ["originalDurationTicks"] = decoder.Description.Duration?.Ticks, ["disposeCalls"] = decoder.DisposeCalls,
                ["lateCalls"] = decoder.LateCalls, ["audioReads"] = decoder.AudioReads, ["videoReads"] = decoder.VideoReads
            });
        var report = new JsonObject
        {
            ["probe"] = "native-media-track-selection", ["completed"] = _completed, ["released"] = _released,
            ["windowClosed"] = true, ["passed"] = _completed && _released && _failures.Count == 0,
            ["nativeFixture"] = _nativePath, ["decodedFixture"] = _decodedPath, ["nativeTracks"] = _nativeTracks,
            ["checks"] = _checks, ["decoderDisposeCalls"] = _decoder?.DisposeCalls,
            ["decoderLateCalls"] = _decoder?.LateCalls, ["canceledSeeks"] = _decoder?.CanceledSeeks,
            ["timeline"] = _timelineObservation,
            ["nativeSelectionFallback"] = _fallbackObservation,
            ["timelineFactoryCalls"] = Volatile.Read(ref _timelineFactoryCalls),
            ["timelineDecoderOpenCalls"] = Volatile.Read(ref _timelineDecoderOpenCalls),
            ["timelineDecoderDisposeCalls"] = _timelineDecoder?.DisposeCalls,
            ["timelineDecoderLateCalls"] = _timelineDecoder?.LateCalls,
            ["timelineVideoReads"] = _timelineDecoder?.VideoReads,
            ["timelineAudioReads"] = _timelineDecoder?.AudioReads,
            ["waveforms"] = _waveformObservations, ["waveformOwners"] = waveformOwners,
            ["waveformFactoryCalls"] = Volatile.Read(ref _waveformFactoryCalls),
            ["failures"] = failures,
            ["remainingGaps"] = new JsonArray("Rendered pixel and audio synchronization measurements", "Game/private-corpus track coverage")
        };
        File.WriteAllText(_reportPath, report.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Uses the production window lifetime when the gallery application retires this probe.</summary>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();
}
