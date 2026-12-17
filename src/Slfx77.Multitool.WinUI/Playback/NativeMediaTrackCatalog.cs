using System.Collections.ObjectModel;
using System.Runtime.ExceptionServices;
using Windows.Foundation.Collections;
using Windows.Media.Core;
using Windows.Media.Playback;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Observes and selects the actual native tracks belonging to one retained playback item.</summary>
/// <remarks>
///     The caller owns the item, source, player and clock. Attach before assigning the item to a player;
///     call Refresh after MediaOpened to capture resolved support information. Callbacks run on the originating
///     thread and must only enqueue owner work without blocking. Queued owner work must still verify ItemIdentity.
///     NativeMediaTrackSupport remains responsible for admission and playback failure policy.
/// </remarks>
public sealed class NativeMediaTrackCatalog : IDisposable
{
    private readonly MediaPlaybackAudioTrackList _audio;
    private readonly NativeMediaTrackIdentityMap<AudioTrack> _audioIdentities;
    private readonly object _callbackGate = new();
    private readonly Action<NativeMediaTrackCatalogSnapshot> _changed;
    private readonly object _gate = new();
    private readonly MediaPlaybackItem _item;
    private readonly MediaPlaybackVideoTrackList _video;
    private readonly NativeMediaTrackIdentityMap<VideoTrack> _videoIdentities;
    private bool _applying;
    private bool _initialized;
    private AudioTrack[] _observedAudio = [];
    private VideoTrack[] _observedVideo = [];
    private bool _retired;
    private NativeMediaTrackCatalogSnapshot _snapshot;
    private bool _unsubscribed;

    /// <summary>
    ///     Installs track-list and selection observations without opening, playing or taking ownership of the borrowed
    ///     item.
    /// </summary>
    /// <param name="item">The playback item retained until this catalog has been disposed.</param>
    /// <param name="changed">Receives snapshots on any native callback thread; it must not block or throw.</param>
    public NativeMediaTrackCatalog(MediaPlaybackItem item, Action<NativeMediaTrackCatalogSnapshot> changed)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(changed);
        _item = item;
        _audio = item.AudioTracks;
        _video = item.VideoTracks;
        _changed = changed;
        var identity = "native-item:" + Guid.NewGuid().ToString("N");
        _audioIdentities = new NativeMediaTrackIdentityMap<AudioTrack>(identity + ":audio:");
        _videoIdentities = new NativeMediaTrackIdentityMap<VideoTrack>(identity + ":video:");
        _snapshot = new NativeMediaTrackCatalogSnapshot(identity, 0, Array.Empty<DecodedMediaTrack>(),
            new DecodedMediaTrackSelection(null, null),
            new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(StringComparer.Ordinal)));
        try
        {
            _item.AudioTracksChanged += OnTracksChanged;
            _item.VideoTracksChanged += OnTracksChanged;
            _audio.SelectedIndexChanged += OnSelectionChanged;
            _video.SelectedIndexChanged += OnSelectionChanged;
            lock (_gate)
            {
                _snapshot = Capture();
                _initialized = true;
            }
        }
        catch (Exception error)
        {
            try
            {
                Dispose();
            }
            catch (Exception cleanup)
            {
                error.Data["NativeMediaTrackCatalog.Retirement"] = this;
                error.Data["NativeMediaTrackCatalog.CleanupFailure"] = cleanup;
            }

            throw;
        }
    }

    /// <summary>The last complete immutable catalog, with an original error attached if a later observation failed.</summary>
    public NativeMediaTrackCatalogSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                return _snapshot;
            }
        }
    }

    /// <summary>Rejects callbacks and removes subscriptions without disposing the borrowed playback item or its source.</summary>
    /// <remarks>Failed unsubscriptions remain retryable; the original first native error is rethrown.</remarks>
    public void Dispose()
    {
        lock (_callbackGate)
        {
            lock (_gate)
            {
                if (_unsubscribed)
                {
                    return;
                }

                _retired = true;
                _initialized = false;
                _audioIdentities.Clear();
                _videoIdentities.Clear();
                _observedAudio = [];
                _observedVideo = [];
            }
        }

        Exception? failure = null;
        Release(() => _item.AudioTracksChanged -= OnTracksChanged, ref failure);
        Release(() => _item.VideoTracksChanged -= OnTracksChanged, ref failure);
        Release(() => _audio.SelectedIndexChanged -= OnSelectionChanged, ref failure);
        Release(() => _video.SelectedIndexChanged -= OnSelectionChanged, ref failure);
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        lock (_gate)
        {
            _unsubscribed = true;
        }
    }

    /// <summary>Captures current native metadata and reports the result without applying admission or fallback policy.</summary>
    /// <returns>The current snapshot; an observation failure retains the last complete tracks and its original error.</returns>
    /// <exception cref="ObjectDisposedException">The borrowed item has been retired from this catalog.</exception>
    public NativeMediaTrackCatalogSnapshot Refresh()
    {
        NativeMediaTrackCatalogSnapshot snapshot;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_retired, this);
            _snapshot = snapshot = Capture();
        }

        Notify(snapshot);
        return snapshot;
    }

    /// <summary>Selects exact supported occurrences in their separate native collections without moving the playback clock.</summary>
    /// <param name="selection">
    ///     At least one current supported same-kind identity; null retains an absent video kind or
    ///     disables audio.
    /// </param>
    /// <returns>The actual native snapshot after both setters; native events may report later changes independently.</returns>
    /// <exception cref="ArgumentException">
    ///     An identity is absent, unsupported, from another item, of the wrong kind, or both
    ///     kinds are disabled.
    /// </exception>
    /// <exception cref="NotSupportedException">The request disables an already selected native video track.</exception>
    /// <remarks>
    ///     Native getter/setter failures are rethrown unchanged and retained in the published snapshot.
    ///     A partially applied native selection is reported as actually observed, never claimed to be the requested pair.
    /// </remarks>
    public NativeMediaTrackCatalogSnapshot ApplySelection(DecodedMediaTrackSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        NativeMediaTrackCatalogSnapshot snapshot;
        Exception? failure = null;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_retired, this);
            _snapshot = Capture();
            if (_snapshot.Error is { } observationError)
            {
                failure = observationError;
            }

            if (failure is null)
            {
                if (selection.VideoTrackId is null && selection.AudioTrackId is null)
                {
                    throw new ArgumentException("At least one supported native track must remain selected.",
                        nameof(selection));
                }

                if (_snapshot.Selection.VideoTrackId is not null && selection.VideoTrackId is null)
                {
                    throw new NotSupportedException(
                        "Disabling a selected native video track is not supported by this playback path.");
                }

                var videoIndex = SelectedIndex(selection.VideoTrackId, DecodedMediaKind.Video);
                var audioIndex = SelectedIndex(selection.AudioTrackId, DecodedMediaKind.Audio);
                _applying = true;
                try
                {
                    // Enable an incoming selected kind before disabling the outgoing sole kind.
                    if (videoIndex >= 0)
                    {
                        SelectVideo(videoIndex);
                        SelectAudio(audioIndex);
                    }
                    else
                    {
                        SelectAudio(audioIndex);
                        SelectVideo(videoIndex);
                    }
                }
                catch (Exception error)
                {
                    failure = error;
                }
                finally
                {
                    _applying = false;
                }

                _snapshot = Capture(failure);
                failure ??= _snapshot.Error;
                if (failure is null && _snapshot.Selection != selection)
                {
                    failure = new InvalidOperationException(
                        "Native track selection changed while applying the requested occurrences.");
                    _snapshot = _snapshot with { Error = failure };
                }
            }

            snapshot = _snapshot;
        }

        Notify(snapshot);
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return snapshot;
    }

    /// <summary>Builds bounded current metadata, preserving the previous complete snapshot if native enumeration fails.</summary>
    /// <param name="selectionFailure">
    ///     An original setter failure that must remain primary even if a follow-up getter also
    ///     fails.
    /// </param>
    /// <returns>A new observation revision with original errors retained.</returns>
    private NativeMediaTrackCatalogSnapshot Capture(Exception? selectionFailure = null)
    {
        var revision = checked(_snapshot.Revision + 1);
        try
        {
            var audioCount = _audio.Count;
            var videoCount = _video.Count;
            if ((long)audioCount + videoCount > NativeMediaTrackSupportPolicy.MaximumTracks)
            {
                throw new InvalidDataException("Native media exceeds the bounded track catalog.");
            }

            var audio = new AudioTrack[audioCount];
            var video = new VideoTrack[videoCount];
            for (var index = 0; index < audio.Length; index++)
            {
                audio[index] = _audio[index];
            }

            for (var index = 0; index < video.Length; index++)
            {
                video[index] = _video[index];
            }

            var audioIds = _audioIdentities.Reconcile(audio);
            var videoIds = _videoIdentities.Reconcile(video);
            var tracks = new List<DecodedMediaTrack>(audio.Length + video.Length);
            var statuses = new Dictionary<string, int>(tracks.Capacity, StringComparer.Ordinal);
            for (var index = 0; index < audio.Length; index++)
            {
                var entry = NativeMediaTrackCatalogEntry.Audio(audio[index], audioIds[index], index);
                tracks.Add(entry.Track);
                statuses.Add(entry.Track.Id, entry.Status);
            }

            for (var index = 0; index < video.Length; index++)
            {
                var entry = NativeMediaTrackCatalogEntry.Video(video[index], videoIds[index], index);
                tracks.Add(entry.Track);
                statuses.Add(entry.Track.Id, entry.Status);
            }

            var selection = new DecodedMediaTrackSelection(SelectedIdentity(videoIds, _video.SelectedIndex),
                SelectedIdentity(audioIds, _audio.SelectedIndex));
            _observedAudio = audio;
            _observedVideo = video;
            return new NativeMediaTrackCatalogSnapshot(_snapshot.ItemIdentity, revision, tracks.AsReadOnly(), selection,
                new ReadOnlyDictionary<string, int>(statuses), selectionFailure);
        }
        catch (Exception error)
        {
            if (selectionFailure is not null && !ReferenceEquals(selectionFailure, error))
            {
                selectionFailure.Data["NativeMediaTrackCatalog.ObservationFailure"] = error;
            }

            return _snapshot with { Revision = revision, Error = selectionFailure ?? error };
        }
    }

    /// <summary>Resolves a supported requested occurrence to its current per-kind native index.</summary>
    /// <param name="id">The exact stable item-scoped occurrence identity, or null to disable this kind.</param>
    /// <param name="kind">The collection whose selection will be changed.</param>
    /// <returns>The native collection index or minus one.</returns>
    private int SelectedIndex(string? id, DecodedMediaKind kind)
    {
        if (id is null)
        {
            return -1;
        }

        var track = _snapshot.Tracks.FirstOrDefault(track => string.Equals(track.Id, id, StringComparison.Ordinal));
        if (track is null || track.Kind != kind || !track.IsSupported || track.NativeIndex is not { } index)
        {
            throw new ArgumentException(
                "The selected native track is absent, unsupported, or has the wrong media kind.", nameof(id));
        }

        return index;
    }

    /// <summary>Rejects a moved audio occurrence before assigning its observed per-kind native index.</summary>
    /// <param name="index">The validated current audio index, or minus one to disable audio.</param>
    private void SelectAudio(int index)
    {
        if (index >= 0 && (index >= _audio.Count || !_audio[index].Equals(_observedAudio[index])))
        {
            throw new InvalidOperationException(
                "The native audio collection changed before selection could be applied.");
        }

        if (_audio.SelectedIndex != index)
        {
            _audio.SelectedIndex = index;
        }
    }

    /// <summary>Rejects a moved video occurrence before assigning its observed per-kind native index.</summary>
    /// <param name="index">The validated current video index, or minus one to disable video.</param>
    private void SelectVideo(int index)
    {
        if (index >= 0 && (index >= _video.Count || !_video[index].Equals(_observedVideo[index])))
        {
            throw new InvalidOperationException(
                "The native video collection changed before selection could be applied.");
        }

        if (_video.SelectedIndex != index)
        {
            _video.SelectedIndex = index;
        }
    }

    /// <summary>Resolves the actual native selection without inventing a default for an unselected collection.</summary>
    /// <param name="identities">Current stable occurrence identities in native collection order.</param>
    /// <param name="selectedIndex">The actual native selected index.</param>
    /// <returns>The selected identity or null.</returns>
    private static string? SelectedIdentity(string[] identities, int selectedIndex)
    {
        if (selectedIndex < -1 || selectedIndex >= identities.Length)
        {
            throw new InvalidDataException("Native media selection is outside its observed track collection.");
        }

        return selectedIndex == -1 ? null : identities[selectedIndex];
    }

    /// <summary>Observes only events from the retained playback item.</summary>
    private void OnTracksChanged(MediaPlaybackItem sender, IVectorChangedEventArgs args)
    {
        if (sender.Equals(_item))
        {
            Changed();
        }
    }

    /// <summary>Observes only either kind-specific list belonging to the retained item.</summary>
    private void OnSelectionChanged(ISingleSelectMediaTrackList sender, object args)
    {
        if (sender.Equals(_audio) || sender.Equals(_video))
        {
            Changed();
        }
    }

    /// <summary>Suppresses transient setter callbacks and rejects retired-item events before examining native state.</summary>
    private void Changed()
    {
        NativeMediaTrackCatalogSnapshot snapshot;
        lock (_gate)
        {
            if (_retired || !_initialized || _applying)
            {
                return;
            }

            _snapshot = snapshot = Capture();
        }

        Notify(snapshot);
    }

    /// <summary>Delivers only the latest live observation, serializing callback delivery against retirement.</summary>
    /// <param name="snapshot">The completed observation to publish outside the native-state lock.</param>
    private void Notify(NativeMediaTrackCatalogSnapshot snapshot)
    {
        lock (_callbackGate)
        {
            lock (_gate)
            {
                if (_retired || snapshot.Revision != _snapshot.Revision)
                {
                    return;
                }
            }

            _changed(snapshot);
        }
    }

    /// <summary>Attempts all independent event removals while preserving the first original unsubscription error.</summary>
    /// <param name="release">One native event removal.</param>
    /// <param name="failure">The original retained failure.</param>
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
