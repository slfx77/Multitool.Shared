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
    private readonly string? _profilePath;
    private readonly ContentControl _root = new();
    private readonly TextBlock _state = new() { Text = "Opening actual native track selection fixture." };
    private readonly NativeMediaPreview _preview = new() { Volume = 0 };
    private readonly NativeMediaSession _media;
    private readonly WindowLifetime _lifetime;
    private readonly CancellationTokenSource _shutdown = new(TimeSpan.FromSeconds(45));
    private readonly JsonArray _checks = [];
    private readonly JsonArray _nativeTracks = [];
    private readonly JsonArray _nativePlaybackObservations = [];
    private readonly List<string> _failures = [];
    private readonly List<Exception> _reportedFailures = [];
    private IAsyncDisposable? _nativeProbeRetirement;
    private readonly ConsoleTraceListener _diagnostics = new(useErrorStream: true);
    private readonly TaskCompletionSource _timelineEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _timelineRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly JsonObject _timelineObservation = new();
    private readonly JsonObject _fallbackObservation = new();
    private readonly JsonObject _profileObservation = new();
    private readonly JsonArray _waveformObservations = [];
    private readonly object _waveformGate = new();
    private readonly List<MediaTrackSelectionProbeDecoder> _waveformDecoders = new(8);
    private int _waveformFactoryCalls;
    private IAsyncDisposable? _nativePcmDiagnosticOwner;
    private NativeMediaProbeDecoderProvider? _nativeProvider;
    private NativeMediaProbeInputOwner? _nativeOwner;
    private NativeMediaProbeInputOwner? _profileOwner;
    private ProfileProbeProvider? _profileProvider;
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
    /// <param name="profilePath">Optional original undersized H.264/AAC fixture requiring an explicit Windows profile refusal.</param>
    internal MediaTrackSelectionProbeWindow(string reportPath, string nativePath, string decodedPath, string? profilePath = null)
    {
        _reportPath = Path.GetFullPath(reportPath);
        _nativePath = Path.GetFullPath(nativePath);
        _decodedPath = Path.GetFullPath(decodedPath);
        _profilePath = profilePath is null ? null : Path.GetFullPath(profilePath);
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
            if (_profilePath is not null) await CheckUnsupportedProfileAsync();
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

    /// <summary>Requires real Windows profile refusal followed by real FFmpeg decoding of the unchanged small-frame source.</summary>
    /// <returns>Completion after acknowledged playback, paused seek, owner retirement and exclusive input reopening.</returns>
    private async Task CheckUnsupportedProfileAsync()
    {
        var path = _profilePath ?? throw new InvalidOperationException("No optional profile fixture was supplied.");
        _profileObservation["fixture"] = path;
        _profileObservation["completed"] = false;
        RecordProgress("Profile fixture: beginning real native metadata admission");
        NativeMediaUnsupportedException? refusal = null;
        try { _ = await NativeFileMediaProbe.ReadAsync(path, _shutdown.Token); }
        catch (NativeMediaUnsupportedException error)
            when (error.Data[WindowsFirstMediaInput.RetirementDataKey] is not IAsyncDisposable)
        {
            refusal = error;
        }
        catch (Exception failure)
        {
            if (failure.Data[WindowsFirstMediaInput.RetirementDataKey] is IAsyncDisposable nativeOwner)
            {
                _nativeProbeRetirement = _nativeProbeRetirement is null || ReferenceEquals(_nativeProbeRetirement, nativeOwner)
                    ? nativeOwner : new MediaInputOwner(_nativeProbeRetirement, nativeOwner);
            }
            throw;
        }
        RecordProgress("Profile fixture: real native metadata admission returned");
        Check("profile-native-explicit-constraint", refusal is
            { NativeErrorCode: 0, ExtendedErrorCode: null, IsMissingCodec: false, InnerException: null } &&
            !string.IsNullOrWhiteSpace(refusal.ProfileConstraint));
        _profileObservation["nativeFailureType"] = refusal!.GetType().FullName;
        _profileObservation["profileConstraint"] = refusal.ProfileConstraint;
        _profileObservation["nativeErrorCode"] = refusal.NativeErrorCode;
        _profileObservation["extendedErrorCode"] = refusal.ExtendedErrorCode;
        _profileObservation["isMissingCodec"] = refusal.IsMissingCodec;
        _profileObservation["nativeDiagnostic"] = refusal.Message;
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        Check("profile-native-probe-reopens-exclusively", true);

        RecordProgress("Profile fixture: beginning Windows-first preparation with actual FFmpeg fallback");
        await _media.ReplaceAsync(async token =>
        {
            _profileProvider = new ProfileProbeProvider(CreateDecodedProvider());
            _profileOwner = new NativeMediaProbeInputOwner(path);
            return await WindowsFirstMediaInput.CreateAsync(new MediaDecoderInput(path, Path.GetFileName(path)),
                new MediaInputOwner(_profileOwner), new DecodedMediaProviderChain([_profileProvider]), token);
        }, cancellationToken: _shutdown.Token);
        RecordProgress("Profile fixture: Windows-first preparation returned");
        await WaitForAsync(() => _media.Tracks.Count == 4 && _media.Player is { } opened &&
            ObserveNative("Profile opening: playback state", () => opened.PlaybackSession.PlaybackState) == MediaPlaybackState.Paused,
            "Profile fixture decoded raw source opened paused");
        var provider = _profileProvider ?? throw new InvalidOperationException("The profile fallback provider was not opened.");
        var owner = _profileOwner ?? throw new InvalidOperationException("The profile input owner was not retained.");
        var player = _media.Player ?? throw new InvalidOperationException("The profile decoded source has no native player.");
        var playback = provider.Decoders.FirstOrDefault()
            ?? throw new InvalidOperationException("Actual FFmpeg did not open the profile fixture.");
        var selection = _media.TrackSelection;
        var selectedVideo = _media.Tracks.Single(track => track.Id == selection.VideoTrackId);
        Check("profile-windows-first-opens-actual-decoder", provider.Calls > 0 && owner.Disposals == 0 &&
            playback.DisposeCalls == 0 && _media.Tracks.All(track => track.IsSupported &&
                track.Id.StartsWith("stream:", StringComparison.Ordinal)));
        Check("profile-small-source-geometry-retained", selectedVideo.Video is { } video &&
            ((video.StoredWidth == 32 && video.StoredHeight == 24) || (video.StoredWidth == 48 && video.StoredHeight == 32)) &&
            _media.Tracks.Where(track => track.Kind == DecodedMediaKind.Video).All(track =>
                track.Video is { StoredWidth: > 0, StoredHeight: > 0 } format &&
                (format.StoredWidth < 48 || format.StoredHeight < 48)));
        _profileObservation["selectedVideoId"] = selection.VideoTrackId;
        _profileObservation["selectedAudioId"] = selection.AudioTrackId;
        _profileObservation["sourceWidth"] = selectedVideo.Video!.StoredWidth;
        _profileObservation["sourceHeight"] = selectedVideo.Video.StoredHeight;
        Check("profile-original-duration-and-seek-contract", playback.Description.Duration is { } duration &&
            playback.Description.SeekKind != DecodedMediaSeekKind.None &&
            duration > TimeSpan.FromSeconds(1) &&
            ObserveNative("Profile opening: native seek availability", () => player.PlaybackSession.CanSeek));
        _profileObservation["originalDurationTicks"] = playback.Description.Duration?.Ticks;
        await CheckNativePlaybackAsync(player, selection, "profile-decoded-small-frames");
        Check("profile-real-audio-video-read-through-raw-bridge", playback is { VideoReads: > 0, AudioReads: > 0, DisposeCalls: 0, LateCalls: 0 });
        RecordProgress("Profile fixture: requesting paused decoded seek to one second");
        _media.Seek(TimeSpan.FromSeconds(1));
        await WaitForAsync(() => ReferenceEquals(player, _media.Player) &&
            ObserveNative("Profile seek: playback state", () => player.PlaybackSession.PlaybackState) == MediaPlaybackState.Paused &&
            Math.Abs((ObserveNative("Profile seek: position", () => player.PlaybackSession.Position) - TimeSpan.FromSeconds(1)).TotalMilliseconds) <= 30,
            "Profile fixture paused decoded seek acknowledged");
        Check("profile-paused-seek-retains-input", owner.Disposals == 0 && playback is { DisposeCalls: 0, LateCalls: 0 } &&
            _media.TrackSelection == selection);
        _profileObservation["pausedSeekPositionTicks"] = ObserveNative("Profile paused seek checkpoint: position", () => player.PlaybackSession.Position).Ticks;
        _profileObservation["videoReadsBeforeClear"] = playback.VideoReads;
        _profileObservation["audioReadsBeforeClear"] = playback.AudioReads;
        _profileObservation["providerCallsBeforeClear"] = provider.Calls;
        RecordProgress("Profile fixture: beginning ClearAsync and complete input retirement");
        await _media.ClearAsync();
        RecordProgress("Profile fixture: ClearAsync and complete input retirement returned");
        Check("profile-input-and-decoders-disposed-once", _media.Player is null && owner.Disposals == 1 &&
            provider.Decoders.All(decoder => decoder is { DisposeCalls: 1, LateCalls: 0 }));
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        Check("profile-fallback-input-reopens-exclusively", true);
        _profileObservation["inputOwnerDisposals"] = owner.Disposals;
        _profileObservation["providerCallsAfterClear"] = provider.Calls;
        _profileObservation["decoderCount"] = provider.Decoders.Length;
        _profileObservation["completed"] = true;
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
        var nativeSelection = new DecodedMediaTrackSelection(video.Id, french.Id);
        RecordProgress("Selecting native French audio and alternate video before fallback");
        await _media.SelectTracksAsync(nativeSelection);
        await CheckNativePlaybackAsync(original, nativeSelection, "fallback-native-selected");
        var nativeWaveform = await WaitForFinalWaveformAsync(previousWaveform, "Native French waveform before fallback");
        CheckNativeWaveform("fallback-native-french-waveform", nativeWaveform, -0.136357f, 0.136061f);
        RecordProgress("Seeking acknowledged paused native French playback to one second before fallback");
        _media.Seek(TimeSpan.FromSeconds(1));
        await WaitForAsync(() => ObserveNative("Native seek: playback state", () => original.PlaybackSession.PlaybackState) == MediaPlaybackState.Paused &&
            Math.Abs((ObserveNative("Native seek: position", () => original.PlaybackSession.Position) - TimeSpan.FromSeconds(1)).TotalMilliseconds) <= 30,
            "Paused native French seek before fallback");
        var position = ObserveNative("Native paused seek checkpoint: position", () => original.PlaybackSession.Position);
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
        RecordProgress("Injecting codec failure after selected native playback and acknowledged paused seek");
        NativeMediaLateFallbackProbe.Inject(_media, original, unsupported);
        NativeMediaLateFallbackProbe.Inject(_media, original, unsupported);
        await WaitForAsync(() => _media.Player is { } replacement && !ReferenceEquals(original, replacement) &&
            ObserveNative("Decoded fallback restore: playback state", () => replacement.PlaybackSession.PlaybackState) == MediaPlaybackState.Paused &&
            Math.Abs((ObserveNative("Decoded fallback restore: position", () => replacement.PlaybackSession.Position) - position).TotalMilliseconds) <= 30,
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
        var decodedState = ObserveNative("Fallback waveform checkpoint: playback state", () => decodedPlayer.PlaybackSession.PlaybackState);
        var decodedPosition = ObserveNative("Fallback waveform checkpoint: position", () => decodedPlayer.PlaybackSession.Position);
        Check("fallback-waveform-retains-paused-playback", provider.Calls >= 2 && owner.Disposals == 0 &&
            ReferenceEquals(decodedPlayer, _media.Player) && _media.TrackSelection == new DecodedMediaTrackSelection(selectedVideo.Id, selected.Id) &&
            decodedState == MediaPlaybackState.Paused && Math.Abs((decodedPosition - position).TotalMilliseconds) <= 30);
        _fallbackObservation["decodedSelectedId"] = selected.Id;
        _fallbackObservation["decodedSelectedLanguage"] = selected.Language;
        _fallbackObservation["decodedSelectedVideoId"] = selectedVideo.Id;
        _fallbackObservation["decodedSelectedVideoWidth"] = selectedVideo.Video!.StoredWidth;
        _fallbackObservation["decodedSelectedVideoHeight"] = selectedVideo.Video.StoredHeight;
        _fallbackObservation["decodedPositionTicks"] = decodedPosition.Ticks;
        _fallbackObservation["decodedState"] = decodedState.ToString();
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
        var opened = await WaitForNativeReadyAsync("All native audio/video tracks");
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
            RecordProgress("Selecting native English audio before independent waveform validation");
            await _media.SelectTracksAsync(new DecodedMediaTrackSelection(oldSelection.VideoTrackId, english.Id));
            oldSelection = _media.TrackSelection;
        }
        Check("native-audio-identities-match-fixture", oldSelection.AudioTrackId == english.Id);
        await CheckNativePlaybackAsync(opened, oldSelection, "native-english");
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
        var player = _media.Player!;
        RecordProgress("Selecting native French audio and alternate video");
        await _media.SelectTracksAsync(selected);
        Check("native-selection-retains-player", ReferenceEquals(player, _media.Player) && _media.TrackSelection == selected);
        await CheckNativePlaybackAsync(player, selected, "native-selected");
        var selectedWaveform = await WaitForFinalWaveformAsync(originalWaveform, "Changed native AAC waveform");
        CheckNativeWaveform("native-selected-waveform", selectedWaveform, -0.136357f, 0.136061f);
        var peakDifference = PeakDifference(originalWaveform, selectedWaveform);
        Check("native-waveform-changes-with-retained-player", ReferenceEquals(player, _media.Player) &&
            _media.TrackSelection.AudioTrackId == french.Id && peakDifference > 0.000001f);
        _waveformObservations.Add(new JsonObject { ["nativePeakDifference"] = peakDifference });
        await OpenNativeAsync();
        await WaitForNativeReadyAsync("Replacement native item tracks");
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
        var restoredSelection = new DecodedMediaTrackSelection("stream:2", "stream:3");
        var entered = decoder.BlockNextSeek(restoredSelection);
        RecordProgress("Decoded departure stage: deferred replacement seek armed; before requesting restored tracks");
        var pending = _media.SelectTracksAsync(restoredSelection);
        RecordProgress("Decoded departure stage: selection returned its pending task; waiting for matching decoder seek");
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

        RecordProgress("Decoded cancellation stage: before arming deferred decoder seek");
        entered = decoder.BlockNextSeek(alternate);
        RecordProgress("Decoded cancellation stage: deferred seek armed; before requesting alternate selection");
        pending = _media.SelectTracksAsync(alternate);
        RecordProgress("Decoded cancellation stage: selection returned its pending task; waiting for decoder seek entry");
        await entered.WaitAsync(TimeSpan.FromSeconds(10), _shutdown.Token);
        RecordProgress("Decoded cancellation stage: decoder seek entered; before canceling source lifetime");
        _decodedLifetime.Cancel();
        RecordProgress("Decoded cancellation stage: source cancellation returned; waiting for selection retirement");
        await pending.WaitAsync(TimeSpan.FromSeconds(10), _shutdown.Token);
        RecordProgress("Decoded cancellation stage: selection retirement task completed");
        await WaitForAsync(() => _media.Player is null && decoder.DisposeCalls == 1, "Canceled selection drains decoder owner");
        Check("source-cancellation-retires-selection", decoder.CanceledSeeks == 1 && decoder.LateCalls == 0);
        var retiredReads = decoder.VideoReads + decoder.AudioReads;
        RecordProgress("Decoded cancellation stage: before opening replacement native input");
        await OpenNativeAsync();
        RecordProgress("Decoded cancellation stage: replacement native preparation returned");
        await WaitForNativeReadyAsync("Native input after canceled decoded selection");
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

    /// <summary>Requires owner-admitted native opening, the complete fixture catalog and an acknowledged paused player.</summary>
    /// <param name="description">The opening checkpoint recorded before each native observation.</param>
    /// <returns>The exact opened player that later selection assertions must retain.</returns>
    private async Task<MediaPlayer> WaitForNativeReadyAsync(string description)
    {
        await WaitForAsync(() => _media.CanSelectTracks && _media.Tracks.Count == 4,
            description + ": owner admitted native opening");
        var player = _media.Player ?? throw new InvalidOperationException("The admitted native player is unavailable.");
        var duration = TimeSpan.Zero;
        await WaitForAsync(() => ReferenceEquals(player, _media.Player) &&
            (duration = ObserveNative(description + ": natural duration", () => player.PlaybackSession.NaturalDuration)) > TimeSpan.Zero &&
            ObserveNative(description + ": playback state", () => player.PlaybackSession.PlaybackState) == MediaPlaybackState.Paused,
            description + ": positive duration and paused state");
        _nativePlaybackObservations.Add(new JsonObject
        {
            ["checkpoint"] = description, ["state"] = MediaPlaybackState.Paused.ToString(),
            ["durationTicks"] = duration.Ticks, ["audioTrackId"] = _media.TrackSelection.AudioTrackId,
            ["videoTrackId"] = _media.TrackSelection.VideoTrackId
        });
        return player;
    }

    /// <summary>Proves selected native playback advances before requesting and acknowledging pause.</summary>
    /// <param name="player">The already opened player that selection must retain.</param>
    /// <param name="selection">The exact audio and video occurrences whose playback is being exercised.</param>
    /// <param name="description">The stable checkpoint prefix for progress, pause and recorded clock evidence.</param>
    /// <returns>Completion only after Playing, at least 100 milliseconds of native clock advancement, and Paused.</returns>
    private async Task CheckNativePlaybackAsync(MediaPlayer player, DecodedMediaTrackSelection selection, string description)
    {
        Check(description + "-selection-before-playback", ReferenceEquals(player, _media.Player) && _media.TrackSelection == selection);
        RecordProgress(description + ": requesting native Play");
        _media.Play();
        await WaitForAsync(() => ReferenceEquals(player, _media.Player) &&
            ObserveNative(description + ": playback state after Play", () => player.PlaybackSession.PlaybackState) == MediaPlaybackState.Playing,
            description + ": acknowledged Playing");
        var firstPosition = ObserveNative(description + ": first playing position", () => player.PlaybackSession.Position);
        var progressedPosition = firstPosition;
        await WaitForAsync(() => ReferenceEquals(player, _media.Player) && _media.TrackSelection == selection &&
            ObserveNative(description + ": playback state during progress", () => player.PlaybackSession.PlaybackState) == MediaPlaybackState.Playing &&
            (progressedPosition = ObserveNative(description + ": advancing position", () => player.PlaybackSession.Position)) - firstPosition >= TimeSpan.FromMilliseconds(100),
            description + ": selected native clock advances");
        _nativePlaybackObservations.Add(new JsonObject
        {
            ["checkpoint"] = description + "-playing", ["state"] = MediaPlaybackState.Playing.ToString(),
            ["firstPositionTicks"] = firstPosition.Ticks, ["positionTicks"] = progressedPosition.Ticks,
            ["audioTrackId"] = selection.AudioTrackId, ["videoTrackId"] = selection.VideoTrackId
        });
        RecordProgress(description + ": requesting native Pause");
        _media.Pause();
        await WaitForAsync(() => ReferenceEquals(player, _media.Player) &&
            ObserveNative(description + ": playback state after Pause", () => player.PlaybackSession.PlaybackState) == MediaPlaybackState.Paused,
            description + ": acknowledged Paused");
        var pausedPosition = ObserveNative(description + ": acknowledged paused position", () => player.PlaybackSession.Position);
        _nativePlaybackObservations.Add(new JsonObject
        {
            ["checkpoint"] = description + "-paused", ["state"] = MediaPlaybackState.Paused.ToString(),
            ["positionTicks"] = pausedPosition.Ticks, ["audioTrackId"] = selection.AudioTrackId,
            ["videoTrackId"] = selection.VideoTrackId
        });
        Check(description + "-playback-and-pause", ReferenceEquals(player, _media.Player) && _media.TrackSelection == selection &&
            progressedPosition - firstPosition >= TimeSpan.FromMilliseconds(100) && pausedPosition >= progressedPosition);
    }

    /// <summary>Identifies an intentional native checkpoint before entering a synchronous WinRT getter.</summary>
    /// <typeparam name="T">The observed native value type.</typeparam>
    /// <param name="description">The exact getter stage retained even if native code does not return.</param>
    /// <param name="observation">The getter needed for this explicit playback assertion.</param>
    /// <returns>The actual native value without changing playback or substituting diagnostic estimates.</returns>
    private T ObserveNative<T>(string description, Func<T> observation)
    {
        RecordProgress("Observing: " + description);
        return observation();
    }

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
                throw new TimeoutException($"{description}; tracks={_media.Tracks.Count}.");
            await Task.Delay(25, _shutdown.Token);
        }
    }

    /// <summary>Records an already observed condition without incidental native getters and makes failed assertions prevent acceptance.</summary>
    /// <param name="name">Stable check identity.</param><param name="passed">The observed result.</param>
    private void Check(string name, bool passed)
    {
        RecordProgress($"Check: {name} = {passed}");
        _checks.Add(new JsonObject { ["name"] = name, ["passed"] = passed });
        if (!passed) throw new InvalidOperationException("Native track selection check failed: " + name);
    }

    /// <summary>Preserves unrecovered native/session failures through the public structured failure event.</summary>
    private void OnMediaFailure(object? sender, Exception error) => ReportFailure(error);

    /// <summary>Retains actual execution or shutdown failures in the final report.</summary>
    /// <param name="error">The original failure and its stack.</param>
    private void ReportFailure(Exception error)
    {
        _reportedFailures.Add(error);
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
        Exception? retirementFailure = null;
        try { await _media.DisposeAsync(); }
        catch (Exception failure) { retirementFailure = failure; }
        try
        {
            if (_nativeProbeRetirement is { } nativeProbe)
            {
                await nativeProbe.DisposeAsync();
                _nativeProbeRetirement = null;
            }
        }
        catch (Exception failure)
        {
            retirementFailure = retirementFailure is null ? failure : new AggregateException(retirementFailure, failure);
        }
        if (retirementFailure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(retirementFailure);
        }
        if (_profileOwner is { Disposals: not 1 } ||
            _profileProvider?.Decoders.Any(decoder => decoder is not { DisposeCalls: 1, LateCalls: 0 }) == true)
            ReportFailure(new InvalidOperationException("Profile fallback owners did not retire exactly once during native shutdown."));
        if (WaveformDecoders().Any(item => item is not { DisposeCalls: 1, LateCalls: 0, VideoReads: 0 }))
            ReportFailure(new InvalidOperationException("Waveform ownership or read isolation failed during native shutdown."));
        _media.FailureReported -= OnMediaFailure;
        _preview.Dispose();
        _decodedLifetime?.Dispose();
        _reportedFailures.Clear();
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
            ["nativePlayback"] = _nativePlaybackObservations,
            ["checks"] = _checks, ["decoderDisposeCalls"] = _decoder?.DisposeCalls,
            ["decoderLateCalls"] = _decoder?.LateCalls, ["canceledSeeks"] = _decoder?.CanceledSeeks,
            ["timeline"] = _timelineObservation,
            ["nativeSelectionFallback"] = _fallbackObservation,
            ["unsupportedProfileRequested"] = _profilePath is not null,
            ["unsupportedProfile"] = _profileObservation,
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
