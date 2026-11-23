using Windows.Media.Core;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns a prepared native media source and the resources that keep its bytes available.</summary>
/// <remarks>
///     Disposal releases the source first, then retained owners in order. A failure preserves unfinished
///     prerequisites for explicit retry; a fallback request can retain the same bytes before native retirement begins.
/// </remarks>
public sealed class PreparedMediaInput : IAsyncDisposable
{
    private readonly bool _disposeNativeSource;
    private readonly IAsyncDisposable[] _retainedOwners;
    private readonly object _retirementGate = new();
    private NativeDecodedPresentation? _decodedPresentation;
    private IDecodedMediaSession? _decodedSession;
    private Func<DecodedMediaTrack, IAudioSource, AudioWaveformCacheRequest?>? _decodedSourceCache;
    private Func<DecodedMediaTrack, AudioWaveformCacheRequest?>? _decodedWaveformCache;
    private bool _disposed;
    private MediaDecoderInput? _fallbackInput;
    private MediaInputOwner? _fallbackOwner;
    private DecodedMediaProviderChain? _fallbackProviders;
    private bool _fallbackRequested;
    private MediaWaveformCacheOptions? _fallbackWaveformCache;
    private NativeMediaFinalDeclineRecovery? _finalDeclineRecovery;
    private Func<IAudioSource, AudioWaveformCacheRequest?>? _nativeSourceCache;
    private Func<DecodedMediaTrack, AudioWaveformCacheRequest?>? _nativeWaveformCache;
    private int _nextOwner;
    private Func<CancellationToken, ValueTask<IDecodedMediaSession>>? _openDecodedWaveform;

    private Func<DecodedMediaTrack, IReadOnlyList<DecodedMediaTrack>, CancellationToken, ValueTask<IAudioSource>>?
        _openNativeWaveform;

    private Task? _retirement;
    private bool _sourceRetired;

    /// <summary>Takes ownership of an already prepared source and a copy of its ordered retention list.</summary>
    /// <param name="source">The source to attach only after player error observation is ready.</param>
    /// <param name="retainedOwners">
    ///     Resources disposed in order after the source, for example a file followed by its source
    ///     lease.
    /// </param>
    /// <exception cref="ArgumentNullException">The source, retention list, or one of its elements is null.</exception>
    public PreparedMediaInput(MediaSource source, params IAsyncDisposable[] retainedOwners)
        : this(source, true, retainedOwners)
    {
    }

    /// <summary>Assigns native-source retirement to this input or to its owning decoded bridge.</summary>
    /// <param name="source">The source borrowed by the native player.</param>
    /// <param name="disposeNativeSource">Whether this owner closes the source before retained resources.</param>
    /// <param name="retainedOwners">Ordered owners of the source's prerequisites.</param>
    private PreparedMediaInput(MediaSource source, bool disposeNativeSource, IAsyncDisposable[] retainedOwners)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(retainedOwners);
        foreach (var owner in retainedOwners)
        {
            ArgumentNullException.ThrowIfNull(owner);
        }

        Source = source;
        _disposeNativeSource = disposeNativeSource;
        _retainedOwners = [.. retainedOwners];
    }

    /// <summary>The prepared source borrowed by the session's native player.</summary>
    public MediaSource Source { get; }

    /// <summary>
    ///     Verified playback metadata when preparation admitted native or fallback tracks; null for older direct
    ///     factories.
    /// </summary>
    /// <remarks>Windows-first preparation publishes this before adoption so consumers need not reopen the input for metadata.</remarks>
    public MediaFileMetadata? MediaMetadata { get; internal set; }

    /// <summary>Opens an independent owning session over the same retained bytes to establish missing timeline extents.</summary>
    public Func<CancellationToken, ValueTask<IDecodedMediaSession>>? OpenTimelineSource { get; private set; }

    /// <summary>Observed source extents, kept separately from the decoder's original metadata.</summary>
    internal DecodedMediaTimeline? Timeline { get; private set; }

    /// <summary>The decoded bridge borrowed by the owning native session for coordinated seek commands.</summary>
    internal DecodedMediaStreamSource? DecodedStream { get; private init; }

    /// <summary>The started disposal task, or null while this input may still be borrowed by native playback.</summary>
    /// <remarks>
    ///     Observing this task never starts disposal. Decoded parents register this dependency before
    ///     adoption so a failed stale-result cleanup cannot release the decoder that the bridge still uses.
    /// </remarks>
    internal Task? Retirement
    {
        get
        {
            lock (_retirementGate)
            {
                return _retirement;
            }
        }
    }

    /// <summary>Whether actual native catalog selection must configure the independent waveform factory.</summary>
    internal bool HasNativeWaveformSource => _openNativeWaveform is not null;

    /// <summary>Optionally opens an independent normalized decoder for the exact same retained source bytes.</summary>
    /// <remarks>
    ///     The factory must never return a player-owned stream. It transfers a separate decoder and lease;
    ///     failed factories release partial resources. NativeMediaSession drains its scan before disposing this input.
    ///     Sound-bank, companion and synthesis choices must match the native preparation's actual inputs.
    /// </remarks>
    public Func<CancellationToken, ValueTask<IAudioSource>>? OpenWaveformSource { get; private set; }

    /// <summary>Optional deferred persistence for the same retained inputs and decoder used by the waveform source.</summary>
    public AudioWaveformCacheRequest? WaveformCache { get; private set; }

    /// <summary>Optional persistence configured from the actual independently opened decoder before audio reads.</summary>
    public Func<IAudioSource, AudioWaveformCacheRequest?>? WaveformSourceCache { get; private set; }

    /// <summary>
    ///     Retires the native source before its prerequisites, sharing active attempts and permitting explicit failure
    ///     retries.
    /// </summary>
    /// <returns>The current retirement attempt; successful steps are not repeated after a failure.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_retirementGate)
        {
            if (_retirement is { IsFaulted: false, IsCanceled: false })
            {
                return new ValueTask(_retirement);
            }

            _disposed = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _retirement = completion.Task;
        }

        _ = RetireAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Retries unfinished native-file prerequisites without repeating native-source or decoded teardown.</summary>
    /// <returns>The current input retirement, or a new attempt over only unfinished retained owners.</returns>
    /// <remarks>
    ///     Called only after the session has drained native playback and independent analysis. Failed native-source
    ///     closure and every decoded input remain blocked on their original retirement; neither is retried here.
    ///     Successful prerequisite steps retain their existing progress through <see cref="DisposeAsync" />.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Input retirement has not started.</exception>
    internal ValueTask RetryRetainedOwnersAsync()
    {
        lock (_retirementGate)
        {
            if (_retirement is null)
            {
                throw new InvalidOperationException("Prepared input retirement has not started.");
            }

            if (!_retirement.IsCompleted || !_sourceRetired || DecodedStream is not null ||
                _decodedPresentation is not null)
            {
                return new ValueTask(_retirement);
            }
        }

        return DisposeAsync();
    }

    /// <summary>Registers an independently owned, source-leased scan before adoption without opening it on the playback path.</summary>
    /// <param name="openSource">Returns a fresh session at its original timeline origin; never the playback session.</param>
    /// <returns>This prepared input, retaining its existing decoder and native bridge.</returns>
    public PreparedMediaInput WithTimelineSource(Func<CancellationToken, ValueTask<IDecodedMediaSession>> openSource)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        lock (_retirementGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (DecodedStream is null)
            {
                throw new InvalidOperationException("Timeline scans require a decoded input.");
            }

            OpenTimelineSource = openSource;
        }

        return this;
    }

    /// <summary>Updates the native seek range only from complete observations of this exact source's track occurrences.</summary>
    internal void ApplyTimeline(DecodedMediaTimeline timeline)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var bridge = DecodedStream ?? throw new InvalidOperationException("The input has no decoded timeline.");
        bridge.ApplyTimeline(timeline);
        Timeline = timeline;
        if (MediaMetadata is { } metadata && bridge.PresentationDuration is { } duration)
        {
            MediaMetadata = new MediaFileMetadata(duration, metadata.AudioTrackCount, metadata.VideoTrackCount,
                metadata.VideoWidth, metadata.VideoHeight);
        }
    }

    /// <summary>Transfers this input's retained decoder parent after successful native-player activation.</summary>
    /// <param name="sourceLifetime">The native session's existing selected-source lifetime.</param>
    /// <returns>The parent to retain across bridge replacement, or null for borrowed, native or previously transferred inputs.</returns>
    /// <remarks>
    ///     The input keeps ownership until this atomic transfer. Afterwards it retires only its bridge, while
    ///     the returned parent observes that retirement before releasing the decoder and its source prerequisites.
    /// </remarks>
    internal NativeDecodedPresentation? TakeDecodedPresentation(CancellationToken sourceLifetime)
    {
        lock (_retirementGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_decodedPresentation is not { } presentation)
            {
                return null;
            }

            presentation.BindSourceLifetime(sourceLifetime);
            presentation.TrackRetirement(() => Retirement);
            _decodedPresentation = null;
            return presentation;
        }
    }

    /// <summary>Registers one decoded fallback over the same retained input before native-session adoption.</summary>
    /// <param name="input">The unchanged prepared-file and source identity.</param>
    /// <param name="owner">The active root retained by this native input.</param>
    /// <param name="providers">Providers consulted only after native unsupported-codec failure.</param>
    /// <param name="waveformCache">Optional application storage carried into a decoded replacement.</param>
    /// <exception cref="InvalidOperationException">Fallback is already registered or the input is a decoded bridge.</exception>
    internal void EnableFallback(MediaDecoderInput input, MediaInputOwner owner, DecodedMediaProviderChain providers,
        MediaWaveformCacheOptions? waveformCache = null)
    {
        EnableFallback(input, owner, providers, waveformCache, null);
    }

    /// <summary>Registers optional application preparation without changing the native session's replacement ownership.</summary>
    /// <param name="input">The exact prepared input retained by this registration.</param>
    /// <param name="owner">The active root whose lease is acquired before native retirement.</param>
    /// <param name="providers">Ordered providers used only after native unsupported-codec failure.</param>
    /// <param name="waveformCache">Optional analysis persistence.</param>
    /// <param name="finalDeclineRecovery">One late application attempt after clean final decoded decline, or null.</param>
    internal void EnableFallback(MediaDecoderInput input, MediaInputOwner owner, DecodedMediaProviderChain providers,
        MediaWaveformCacheOptions? waveformCache, NativeMediaFinalDeclineRecovery? finalDeclineRecovery)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(providers);
        lock (_retirementGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_fallbackOwner is not null || DecodedStream is not null)
            {
                throw new InvalidOperationException("Only an original native input can register one decoded fallback.");
            }

            _fallbackInput = input;
            _fallbackOwner = owner;
            _fallbackProviders = providers;
            _fallbackWaveformCache = waveformCache;
            _finalDeclineRecovery = finalDeclineRecovery;
        }
    }

    /// <summary>Acquires a fallback lease synchronously before the owning native input can begin retirement.</summary>
    /// <param name="selection">Observed native occurrences to preserve, or null before a selection is available.</param>
    /// <returns>A single-use owning preparation request, or null for absent, claimed or retired fallback registration.</returns>
    /// <remarks>
    ///     The request snapshots waveform configuration over these same immutable bytes. A decoded replacement
    ///     has no fallback registration, preventing an unsupported decoded source from recursively trying the same providers.
    /// </remarks>
    internal PreparedMediaFallbackRequest? TryCreateFallbackRequest(NativeMediaFallbackSelection? selection = null)
    {
        lock (_retirementGate)
        {
            if (_disposed || _fallbackRequested || _fallbackOwner is null)
            {
                return null;
            }

            var request = new PreparedMediaFallbackRequest(_fallbackOwner, _fallbackInput!, _fallbackProviders!,
                _openNativeWaveform is null ? OpenWaveformSource : null,
                _openNativeWaveform is null ? WaveformCache : null, _fallbackWaveformCache, selection,
                _finalDeclineRecovery);
            _fallbackRequested = true;
            return request;
        }
    }

    /// <summary>Connects a custom decoded session to the existing native playback owner without transcoding a file.</summary>
    /// <param name="session">
    ///     The owning decoder session aligned to its timeline origin with no consumed samples, transferred
    ///     after successful native bridge creation.
    /// </param>
    /// <param name="maximumBufferedSamples">The maximum samples retained by the attached native bridge.</param>
    /// <param name="maximumBufferedBytes">
    ///     The maximum logical payload bytes charged to queued and native in-flight samples, excluding allocator overhead.
    ///     Each video sample is charged its stored bytes plus its enlarged native copy (
    ///     <see cref="VideoPresentationFit.SampleBytes" />).
    /// </param>
    /// <param name="presentationScale">
    ///     The positive whole factor by which the bridge enlarges each stored frame,
    ///     nearest-neighbor, before Windows sees it.
    /// </param>
    /// <param name="ownsSession">
    ///     Whether this input owns the session until native adoption transfers it to a retained
    ///     presentation parent. False borrows an already retained session; its owner must drain the old bridge and seek
    ///     it back to TimelineOrigin before adopting it again.
    /// </param>
    /// <returns>An input whose bridge closes native requests and drains decoding before releasing source prerequisites.</returns>
    /// <remarks>
    ///     The decoder session must own its source leases; do not attach dependent leases after the bridge as separately
    ///     disposable owners.
    ///     For direct callers, failed native admission leaves session ownership with the caller. Through
    ///     <see cref="NativeMediaSession.PresentDecodedAsync" /> ownership instead transfers to the native session as soon as
    ///     the consumer's factory returns, and that owner disposes the session on every later failure.
    /// </remarks>
    public static PreparedMediaInput FromDecoded(IDecodedMediaSession session, int maximumBufferedSamples = 8,
        long maximumBufferedBytes = 128L * 1024 * 1024, int presentationScale = 1, bool ownsSession = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        var selection = session.Selection;
        var video = session.Description.Tracks.SingleOrDefault(track =>
            track.Id == selection.VideoTrackId && track.Kind == DecodedMediaKind.Video)?.Video;
        var metadata = new MediaFileMetadata(session.Description.Duration, selection.AudioTrackId is null ? 0 : 1,
            selection.VideoTrackId is null ? 0 : 1, video?.StoredWidth, video?.StoredHeight);
        var presentation = ownsSession
            ? new NativeDecodedPresentation(session,
                new VideoPresentationOptions(maximumBufferedSamples), video,
                (maximumBufferedSamples, maximumBufferedBytes), presentationScale, CancellationToken.None)
            : null;
        var bridge = DecodedMediaStreamSource.Create(session, maximumBufferedSamples, maximumBufferedBytes,
            presentationScale, false);
        return new PreparedMediaInput(bridge.Source, false, [bridge])
        {
            DecodedStream = bridge,
            MediaMetadata = metadata,
            _decodedPresentation = presentation,
            _decodedSession = session
        };
    }

    /// <summary>
    ///     Copies independent analysis for the same retained source, rebuilding decoded waveforms for the selected audio
    ///     occurrence.
    /// </summary>
    /// <param name="replacement">The newly prepared bridge over this same retained decoder, before adoption.</param>
    /// <remarks>
    ///     An explicit nonselectable waveform survives only an unchanged audio selection. Shared decoded
    ///     factories open independent audio-only sessions; no old PCM cursor or waveform is reused for another track.
    /// </remarks>
    internal void CopyAnalysisTo(PreparedMediaInput replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        var sameSource = _decodedSession is not null && ReferenceEquals(_decodedSession, replacement._decodedSession);
        var unchangedAudio = sameSource && DecodedStream?.Selection.AudioTrackId is { } previous &&
                             replacement.DecodedStream?.Selection.AudioTrackId == previous;
        lock (replacement._retirementGate)
        {
            ObjectDisposedException.ThrowIf(replacement._disposed, replacement);
            replacement.OpenWaveformSource = unchangedAudio ? OpenWaveformSource : null;
            replacement.WaveformCache = unchangedAudio ? WaveformCache : null;
            replacement.WaveformSourceCache = unchangedAudio ? WaveformSourceCache : null;
            if (!sameSource)
            {
                return;
            }

            replacement.OpenTimelineSource = OpenTimelineSource;
            if (Timeline is not null)
            {
                replacement.ApplyTimeline(Timeline);
            }

            if (_openDecodedWaveform is not null)
            {
                replacement.WithDecodedWaveformSource(_openDecodedWaveform, _decodedWaveformCache, _decodedSourceCache);
            }
        }
    }

    /// <summary>Registers independent waveform sessions for each supported audio occurrence before native adoption.</summary>
    /// <param name="openSource">Opens a fresh owning session over the exact retained source bytes, never the playback session.</param>
    /// <param name="createCache">
    ///     Optional track-specific persistence with the complete decoder, source and companion identity.
    ///     <param name="createSourceCache">
    ///         Optional deferred identity configured from the independently opened decoder before
    ///         sample reads.
    ///     </param>
    ///     Null leaves persistence disabled rather than inventing a decoder or interpretation fingerprint.
    /// </param>
    /// <returns>This prepared input; waveform opening and scanning remain asynchronous and independent of playback.</returns>
    /// <remarks>
    ///     Source ownership must outlive the returned cursor. Selection changes reopen this factory with the
    ///     new audio occurrence; explicit WithWaveformSource calls replace this selectable configuration.
    /// </remarks>
    public PreparedMediaInput WithDecodedWaveformSource(
        Func<CancellationToken, ValueTask<IDecodedMediaSession>> openSource,
        Func<DecodedMediaTrack, AudioWaveformCacheRequest?>? createCache = null,
        Func<DecodedMediaTrack, IAudioSource, AudioWaveformCacheRequest?>? createSourceCache = null)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        lock (_retirementGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var bridge = DecodedStream ??
                         throw new InvalidOperationException("Decoded waveforms require a decoded input.");
            var audio = bridge.Description.Tracks.SingleOrDefault(track => track.Id == bridge.Selection.AudioTrackId &&
                                                                           track.Kind == DecodedMediaKind.Audio &&
                                                                           track.IsSupported);
            var cache = audio is null ? null : createCache?.Invoke(audio);
            _openNativeWaveform = null;
            _nativeWaveformCache = null;
            _openDecodedWaveform = openSource;
            _decodedWaveformCache = createCache;
            _decodedSourceCache = createSourceCache;
            _nativeSourceCache = null;
            WaveformSourceCache = audio is null || createSourceCache is null
                ? null
                : source => createSourceCache(audio, source);
            WaveformCache = cache;
            OpenWaveformSource = audio is null
                ? null
                : token => DecodedMediaAudioSource.OpenAsync(openSource, bridge.Description, audio.Id, token);
        }

        return this;
    }

    /// <summary>Registers optional independent PCM decoding keyed by the actual selected native track.</summary>
    /// <param name="openSource">
    ///     Returns an owning cursor over the same retained bytes, given the selected occurrence and
    ///     complete native catalog for explicit source binding.
    /// </param>
    /// <param name="createCache">
    ///     Optional complete track/decoder/input identity; no native item or temporary-path key is
    ///     synthesized.
    /// </param>
    /// <param name="createSourceCache">
    ///     Optional deferred identity configured from the independently opened decoder before
    ///     sample reads.
    /// </param>
    /// <returns>This input, with no file access or decoding performed during registration.</returns>
    /// <remarks>
    ///     The catalog supplies track identity after opening. A native-to-decoded fallback establishes its
    ///     own factory instead of copying a source-reader factory bound to the retired native input.
    /// </remarks>
    public PreparedMediaInput WithNativeWaveformSource(
        Func<DecodedMediaTrack, IReadOnlyList<DecodedMediaTrack>, CancellationToken, ValueTask<IAudioSource>>
            openSource,
        Func<DecodedMediaTrack, AudioWaveformCacheRequest?>? createCache = null,
        Func<IAudioSource, AudioWaveformCacheRequest?>? createSourceCache = null)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        lock (_retirementGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (DecodedStream is not null)
            {
                throw new InvalidOperationException("Native waveform selection requires a native input.");
            }

            _openNativeWaveform = openSource;
            _nativeWaveformCache = createCache;
            _nativeSourceCache = createSourceCache;
            _decodedSourceCache = null;
            WaveformSourceCache = null;
            _openDecodedWaveform = null;
            _decodedWaveformCache = null;
            OpenWaveformSource = null;
            WaveformCache = null;
        }

        return this;
    }

    /// <summary>Snapshots a current supported native audio occurrence without borrowing the native player or its clock.</summary>
    internal void SelectNativeWaveform(DecodedMediaTrack? selected, IReadOnlyList<DecodedMediaTrack> catalog)
    {
        lock (_retirementGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_openNativeWaveform is not { } openSource)
            {
                return;
            }

            if (selected is not { Kind: DecodedMediaKind.Audio, IsSupported: true })
            {
                selected = null;
            }

            var cache = selected is null ? null : _nativeWaveformCache?.Invoke(selected);
            var tracks = catalog.ToArray();
            OpenWaveformSource = selected is null ? null : token => openSource(selected, tracks, token);
            WaveformSourceCache = selected is null ? null : _nativeSourceCache;
            WaveformCache = cache;
        }
    }

    /// <summary>Attaches optional waveform decoding before transferring this input to a native session.</summary>
    /// <param name="openSource">An independent decoder factory bound to the same already retained input bytes.</param>
    /// <returns>This same owned input; no source, file, bytes or retention owners are copied or transferred.</returns>
    /// <remarks>Configure only during preparation, before adoption. Existing FromWaveAsync behavior is unchanged.</remarks>
    public PreparedMediaInput WithWaveformSource(Func<CancellationToken, ValueTask<IAudioSource>> openSource)
    {
        return WithWaveformSource(openSource, null);
    }

    /// <summary>Attaches waveform decoding and optional deferred persistence before transferring ownership.</summary>
    /// <param name="openSource">Independent decoder for the same retained native playback inputs.</param>
    /// <param name="cacheRequest">Complete input identity and envelope options, resolved only on the background scan.</param>
    /// <returns>This input, with no preparation, hashing or file access performed here.</returns>
    public PreparedMediaInput WithWaveformSource(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        AudioWaveformCacheRequest? cacheRequest)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        lock (_retirementGate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _openDecodedWaveform = null;
            _decodedWaveformCache = null;
            _openNativeWaveform = null;
            _nativeWaveformCache = null;
            OpenWaveformSource = openSource;
            WaveformCache = cacheRequest;
            _decodedSourceCache = null;
            _nativeSourceCache = null;
            WaveformSourceCache = null;
        }

        return this;
    }

    /// <summary>Creates a file source, taking retention ownership only when construction succeeds.</summary>
    /// <param name="path">The absolute prepared-file path, owned independently of mutable source paths.</param>
    /// <param name="retainedOwners">Resources disposed after the native source, in the supplied order.</param>
    /// <returns>An input owned by the caller until a session accepts it.</returns>
    /// <exception cref="ArgumentException">The path is not absolute or a retention owner is invalid.</exception>
    public static PreparedMediaInput FromFile(string path, params IAsyncDisposable[] retainedOwners)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("A prepared file requires an absolute path.", nameof(path));
        }

        var source = MediaSource.CreateFromUri(new Uri(path));
        try
        {
            return new PreparedMediaInput(source, retainedOwners);
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    /// <summary>Prepares complete WAVE bytes through the common encoded-byte file writer.</summary>
    /// <param name="wave">The existing WAVE payload, unchanged until this operation completes.</param>
    /// <param name="cancellationToken">Cancels file preparation and releases incomplete output.</param>
    /// <param name="retainedOwners">Owners transferred only on success and disposed after the prepared file.</param>
    /// <returns>A paused-player input; the adapter remains responsible for validating WAVE contents.</returns>
    public static Task<PreparedMediaInput> FromWaveAsync(ReadOnlyMemory<byte> wave,
        CancellationToken cancellationToken = default, params IAsyncDisposable[] retainedOwners)
    {
        return FromBytesAsync(wave, ".wav", cancellationToken, retainedOwners);
    }

    /// <summary>Prepares one encoded media payload without decoding it or caching it by source path.</summary>
    /// <param name="bytes">The already encoded payload, borrowed unchanged until completion.</param>
    /// <param name="extension">The adapter-identified filename extension, such as .wav or .mp3.</param>
    /// <param name="cancellationToken">Cancels preparation and releases incomplete output.</param>
    /// <param name="retainedOwners">Owners transferred only on success and disposed after the prepared file.</param>
    /// <returns>A native input that owns its independent prepared file.</returns>
    public static async Task<PreparedMediaInput> FromBytesAsync(ReadOnlyMemory<byte> bytes, string extension,
        CancellationToken cancellationToken = default, params IAsyncDisposable[] retainedOwners)
    {
        ArgumentNullException.ThrowIfNull(retainedOwners);
        foreach (var owner in retainedOwners)
        {
            ArgumentNullException.ThrowIfNull(owner);
        }

        var owners = retainedOwners.ToArray();
        var file = await PreparedMediaFile.CreateAsync(bytes, extension, cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return FromFile(file.FilePath, [file, .. owners]);
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    /// <summary>Stops at the first failed dependent so later input prerequisites remain available for a safe retry.</summary>
    /// <param name="completion">The shared result registered before any owner can reenter disposal.</param>
    private async Task RetireAsync(TaskCompletionSource completion)
    {
        try
        {
            if (!_sourceRetired)
            {
                if (_disposeNativeSource)
                {
                    Source.Dispose();
                }

                _sourceRetired = true;
            }

            while (_nextOwner < _retainedOwners.Length)
            {
                await _retainedOwners[_nextOwner].DisposeAsync();
                _nextOwner++;
            }

            if (_decodedPresentation is { } presentation)
            {
                await presentation.DisposeAsync();
            }

            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(new AggregateException(error));
        }
    }
}
