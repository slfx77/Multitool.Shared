using System.Runtime.ExceptionServices;
using Windows.Foundation.Collections;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Observes bounded native track support before opening and reports failures for the currently selected tracks.</summary>
/// <remarks>
///     This observer does not own the playback item or change selections. Attach before assigning the item
///     to a player and activate after MediaOpened. Callbacks may arrive on native threads; the owner must reject
///     callbacks from retired sources and dispose this observer before disposing the player's source.
/// </remarks>
public sealed class NativeMediaTrackSupport : IDisposable
{
    private readonly Dictionary<AudioTrack, Exception?> _audio = [];
    private readonly object _gate = new();
    private readonly MediaPlaybackItem _item;
    private readonly Action<Exception> _reportFailure;
    private readonly Dictionary<VideoTrack, Exception?> _video = [];
    private bool _active;
    private bool _disposed;

    /// <summary>Installs collection, selection and per-track failure handlers without opening or playing the borrowed source.</summary>
    /// <param name="item">A borrowed playback item retained by the caller until this observer is disposed.</param>
    /// <param name="reportFailure">Receives established failures outside the observer's lock; it must not throw.</param>
    /// <exception cref="InvalidDataException">The existing audio/video track count exceeds the bounded profile.</exception>
    public NativeMediaTrackSupport(MediaPlaybackItem item, Action<Exception> reportFailure)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(reportFailure);
        _item = item;
        _reportFailure = reportFailure;
        try
        {
            _item.AudioTracksChanged += OnTracksChanged;
            _item.VideoTracksChanged += OnTracksChanged;
            _item.AudioTracks.SelectedIndexChanged += OnSelectionChanged;
            _item.VideoTracks.SelectedIndexChanged += OnSelectionChanged;
            lock (_gate) RefreshTracks();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Rejects late callbacks and removes every subscription without disposing the borrowed playback item.</summary>
    public void Dispose()
    {
        AudioTrack[] audio;
        VideoTrack[] video;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _active = false;
            audio = [.. _audio.Keys];
            video = [.. _video.Keys];
            _audio.Clear();
            _video.Clear();
        }

        Exception? failure = null;
        Release(() => _item.AudioTracksChanged -= OnTracksChanged, ref failure);
        Release(() => _item.VideoTracksChanged -= OnTracksChanged, ref failure);
        Release(() => _item.AudioTracks.SelectedIndexChanged -= OnSelectionChanged, ref failure);
        Release(() => _item.VideoTracks.SelectedIndexChanged -= OnSelectionChanged, ref failure);
        foreach (var track in audio) Release(() => track.OpenFailed -= OnAudioOpenFailed, ref failure);
        foreach (var track in video) Release(() => track.OpenFailed -= OnVideoOpenFailed, ref failure);
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>Checks native opening results immediately and enables observation of later selection or track failures.</summary>
    /// <remarks>
    ///     On the first call only, an unselected kind with exclusively unsupported detected tracks fails admission.
    ///     Later minus-one selections are intentional deselection and do not trigger fallback. A supported or degraded
    ///     alternative within the documented decoder profile prevents the initial inference. Unknown native status alone
    ///     never proves decoder unavailability; a separately established profile constraint retains its own evidence.
    /// </remarks>
    /// <exception cref="NativeMediaUnsupportedException">
    ///     A selected track, or every initially unselected track of a kind,
    ///     has explicit unsupported status or falls outside an established native decoder profile.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The observer has retired.</exception>
    public void Activate()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            RefreshTracks();
            var failure = Inspect(!_active);
            _active = true;
            if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>Reconciles bounded subscriptions against the current native collections, pruning removed track owners.</summary>
    private void RefreshTracks()
    {
        var audioCount = _item.AudioTracks.Count;
        var videoCount = _item.VideoTracks.Count;
        if ((long)audioCount + videoCount > NativeMediaTrackSupportPolicy.MaximumTracks)
            throw new InvalidDataException("Native media exceeds the supported audio/video track count.");
        var currentAudio = new HashSet<AudioTrack>();
        for (var index = 0; index < audioCount; index++)
        {
            var track = _item.AudioTracks[index];
            currentAudio.Add(track);
            if (_audio.ContainsKey(track)) continue;
            _audio.Add(track, null);
            track.OpenFailed += OnAudioOpenFailed;
        }

        foreach (var track in _audio.Keys.ToArray())
        {
            if (currentAudio.Contains(track)) continue;
            track.OpenFailed -= OnAudioOpenFailed;
            _audio.Remove(track);
        }

        var currentVideo = new HashSet<VideoTrack>();
        for (var index = 0; index < videoCount; index++)
        {
            var track = _item.VideoTracks[index];
            currentVideo.Add(track);
            if (_video.ContainsKey(track)) continue;
            _video.Add(track, null);
            track.OpenFailed += OnVideoOpenFailed;
        }

        foreach (var track in _video.Keys.ToArray())
        {
            if (currentVideo.Contains(track)) continue;
            track.OpenFailed -= OnVideoOpenFailed;
            _video.Remove(track);
        }
    }

    /// <summary>Checks the actual selected index and preserves every track's original opening error.</summary>
    /// <param name="initialAdmission">Whether initial absent-selection inference is allowed.</param>
    /// <returns>The first established selected-track failure, or null.</returns>
    private Exception? Inspect(bool initialAdmission)
    {
        var audioCount = _item.AudioTracks.Count;
        var videoCount = _item.VideoTracks.Count;
        if ((long)audioCount + videoCount > NativeMediaTrackSupportPolicy.MaximumTracks)
            throw new InvalidDataException("Native media exceeds the supported audio/video track count.");
        var audio = new NativeMediaTrackSupportState[audioCount];
        for (var index = 0; index < audio.Length; index++)
        {
            var track = _item.AudioTracks[index];
            _audio.TryGetValue(track, out var error);
            audio[index] = new NativeMediaTrackSupportState((int)track.SupportInfo.DecoderStatus, error);
        }

        var failure =
            NativeMediaTrackSupportPolicy.Inspect(audio, _item.AudioTracks.SelectedIndex, initialAdmission, "audio");
        if (failure is not null) return failure;
        var video = new NativeMediaTrackSupportState[videoCount];
        for (var index = 0; index < video.Length; index++)
        {
            var track = _item.VideoTracks[index];
            _video.TryGetValue(track, out var error);
            var encoding = track.GetEncodingProperties();
            var profileReason = NativeVideoProfilePolicy.GetUnsupportedReason(
                encoding?.Subtype, encoding?.Width ?? 0, encoding?.Height ?? 0);
            video[index] = new NativeMediaTrackSupportState((int)track.SupportInfo.DecoderStatus, error, profileReason);
        }

        return NativeMediaTrackSupportPolicy.Inspect(video, _item.VideoTracks.SelectedIndex, initialAdmission, "video");
    }

    /// <summary>Installs handlers for inserted tracks before examining their selected support status.</summary>
    private void OnTracksChanged(MediaPlaybackItem sender, IVectorChangedEventArgs args)
    {
        Changed();
    }

    /// <summary>Checks only the new explicit selection without inferring fallback from later deselection.</summary>
    private void OnSelectionChanged(ISingleSelectMediaTrackList sender, object args)
    {
        Changed();
    }

    /// <summary>
    ///     Captures an original audio opening failure without interpreting an unselected alternate as a whole-file
    ///     failure.
    /// </summary>
    private void OnAudioOpenFailed(AudioTrack sender, AudioTrackOpenFailedEventArgs args)
    {
        Changed(sender, args.ExtendedError);
    }

    /// <summary>
    ///     Captures an original video opening failure without interpreting an unselected alternate as a whole-file
    ///     failure.
    /// </summary>
    private void OnVideoOpenFailed(VideoTrack sender, VideoTrackOpenFailedEventArgs args)
    {
        Changed(videoTrack: sender, error: args.ExtendedError);
    }

    /// <summary>Serializes native callbacks and reports established failures only after releasing the observation lock.</summary>
    /// <param name="audioTrack">The failing audio track, when supplied.</param>
    /// <param name="error">The original opening error.</param>
    /// <param name="videoTrack">The failing video track, when supplied.</param>
    private void Changed(AudioTrack? audioTrack = null, Exception? error = null, VideoTrack? videoTrack = null)
    {
        Exception? failure = null;
        lock (_gate)
        {
            if (_disposed) return;
            try
            {
                RefreshTracks();
                if (audioTrack is not null && _audio.ContainsKey(audioTrack)) _audio[audioTrack] = error;
                if (videoTrack is not null && _video.ContainsKey(videoTrack)) _video[videoTrack] = error;
                if (_active) failure = Inspect(false);
            }
            catch (Exception caught)
            {
                failure = caught;
            }
        }

        if (failure is not null) _reportFailure(failure);
    }

    /// <summary>Attempts each independent handler removal while retaining the first cleanup failure.</summary>
    /// <param name="release">One unsubscription action.</param>
    /// <param name="failure">The retained first error.</param>
    private static void Release(Action release, ref Exception? failure)
    {
        try
        {
            release();
        }
        catch (Exception error)
        {
            failure ??= error;
        }
    }
}
