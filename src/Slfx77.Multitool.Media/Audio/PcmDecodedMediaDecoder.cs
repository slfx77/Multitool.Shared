using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Adapts an existing normalized PCM source to coordinated decoded-media ownership and timing.</summary>
/// <remarks>
///     The shared session serializes calls. Construction transfers ownership only on success; disposal releases
///     dependent owners only after the PCM source drains successfully. Retirement permanently closes admission;
///     a later explicit disposal retries only the failed prerequisite and its remaining dependents.
/// </remarks>
public sealed class PcmDecodedMediaDecoder : IDecodedMediaDecoder, IAudioAnalysisIdentityProvider
{
    private readonly MediaInputOwner _inputOwner;
    private readonly IAudioSource _source;
    private bool _admissionClosed;
    private long _nextFrame;
    private bool _readFailed;

    /// <summary>Owns one independently positioned PCM cursor and its dependent source leases.</summary>
    /// <param name="source">The source at frame zero, or a seekable source with an explicit current frame.</param>
    /// <param name="trackId">The stable occurrence identity of the source's audio track.</param>
    /// <param name="codec">The adapter's actual implemented sample or codec identity.</param>
    /// <param name="timelineOrigin">The source time corresponding to audio frame zero.</param>
    /// <param name="retainedOwners">Prerequisites released in order only after successful PCM disposal.</param>
    public PcmDecodedMediaDecoder(IAudioSource source, string trackId, string codec,
        TimeSpan timelineOrigin = default, params IAsyncDisposable[] retainedOwners)
        : this(source, CreateTrack(source, trackId, codec), timelineOrigin, retainedOwners)
    {
    }

    /// <summary>Owns one PCM cursor while retaining the original source occurrence's complete track metadata.</summary>
    /// <param name="source">The source at frame zero, or a seekable source with an explicit current frame.</param>
    /// <param name="track">The supported audio occurrence whose normalized format exactly matches the PCM source.</param>
    /// <param name="timelineOrigin">The established source time corresponding to audio frame zero.</param>
    /// <param name="retainedOwners">Prerequisites released in order only after successful PCM disposal.</param>
    /// <exception cref="ArgumentException">The occurrence is not supported audio or its format contradicts the source.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The PCM source's sample count, format or cursor is invalid.</exception>
    public PcmDecodedMediaDecoder(IAudioSource source, DecodedMediaTrack track,
        TimeSpan timelineOrigin = default, params IAsyncDisposable[] retainedOwners)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(retainedOwners);
        foreach (var owner in retainedOwners)
        {
            ArgumentNullException.ThrowIfNull(owner);
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(source.SampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(source.Channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(source.Channels, 32);
        if (source.FrameCount is { } count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
        }

        var seekable = source as ISeekableAudioSource;
        _nextFrame = seekable?.FramePosition ?? 0;
        ArgumentOutOfRangeException.ThrowIfNegative(_nextFrame);
        if (source.FrameCount is { } frames)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(_nextFrame, frames);
        }

        if (track.Kind != DecodedMediaKind.Audio || !track.IsSupported || track.Video is not null ||
            track.Audio is not { } format || format.SampleRate != source.SampleRate ||
            format.Channels != source.Channels)
        {
            throw new ArgumentException("The supported audio occurrence must match the actual PCM format.",
                nameof(track));
        }

        Selection = new DecodedMediaTrackSelection(null, track.Id);
        Description = DecodedMediaDescriptionValidation.Copy(new DecodedMediaDescription([track],
            timelineOrigin,
            source.FrameCount is { } length ? MediaSampleTime.FromFrames(length, source.SampleRate) : null,
            seekable?.SeekKind ?? DecodedMediaSeekKind.None), new DecodedMediaSessionLimits());
        DecodedMediaDescriptionValidation.Selection(Description, Selection);
        _source = source;
        _inputOwner = new MediaInputOwner([source, .. retainedOwners]);
    }

    /// <summary>The single implemented PCM track with its original sample rate, channels and timing.</summary>
    public DecodedMediaDescription Description { get; }

    /// <summary>The one selected audio track; this adapter does not invent a video stream.</summary>
    public DecodedMediaTrackSelection Selection { get; }

    /// <summary>Forwards the actual PCM renderer's complete identity without reading or repositioning samples.</summary>
    /// <param name="cancellationToken">Cancels identity inspection before or after the underlying operation drains.</param>
    /// <returns>The retained source's identity, or null when the source cannot establish one.</returns>
    public async ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _admissionClosed), this);
        cancellationToken.ThrowIfCancellationRequested();
        var identity = _source is IAudioAnalysisIdentityProvider provider
            ? await provider.GetAnalysisIdentityAsync(cancellationToken).ConfigureAwait(false)
            : null;
        cancellationToken.ThrowIfCancellationRequested();
        return identity;
    }

    /// <summary>Reports the absence of video without advancing audio.</summary>
    /// <param name="cancellationToken">Cancels the request before returning.</param>
    /// <returns>No video frame.</returns>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _admissionClosed), this);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<VideoFrame?>(null);
    }

    /// <summary>Reads complete PCM frames into the shared session's bounded destination.</summary>
    /// <param name="samples">The caller-owned interleaved float buffer.</param>
    /// <param name="cancellationToken">Cancels the underlying decoder.</param>
    /// <returns>The original integer frame position and its exact presentation timestamp.</returns>
    /// <exception cref="InvalidDataException">The decoder returned an incomplete, oversized or out-of-range result.</exception>
    public async ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _admissionClosed), this);
        if (_readFailed)
        {
            throw new InvalidOperationException("The PCM cursor must be repositioned after a failed read.");
        }

        var start = _nextFrame;
        try
        {
            var count = await _source.ReadAsync(samples, cancellationToken).ConfigureAwait(false);
            if (count < 0 || count > samples.Length || count % _source.Channels != 0)
            {
                throw new InvalidDataException("The PCM decoder returned an invalid complete-frame count.");
            }

            var frames = count / _source.Channels;
            var end = checked(start + frames);
            if (_source.FrameCount is { } limit && end > limit)
            {
                throw new InvalidDataException("The PCM decoder exceeded its declared frame count.");
            }

            _nextFrame = end;
            return new DecodedAudioReadResult(start, frames,
                Description.TimelineOrigin + MediaSampleTime.FromFrames(start, _source.SampleRate));
        }
        catch
        {
            _readFailed = true;
            throw;
        }
    }

    /// <summary>Repositions the selected PCM track and reports its aligned absolute presentation time.</summary>
    /// <param name="request">The requested source-timeline position and unchanged audio selection.</param>
    /// <param name="cancellationToken">Cancels source repositioning.</param>
    /// <returns>The complete-frame position actually accepted by the decoder.</returns>
    /// <exception cref="NotSupportedException">The selected track or requested repositioning is unsupported.</exception>
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _admissionClosed), this);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Selection != Selection)
        {
            throw new NotSupportedException("The PCM source has one fixed audio track.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(request.Position, Description.TimelineOrigin);
        var elapsed = request.Position - Description.TimelineOrigin;
        // The advertised endpoint is quantized to native ticks; mapping that endpoint back
        // through floor division must still reach EOF instead of the preceding frame.
        var requested = _source.FrameCount is { } length &&
                        elapsed >= MediaSampleTime.FromFrames(length, _source.SampleRate)
            ? length
            : MediaSampleTime.ToFrame(elapsed, _source.SampleRate);
        if (_source is ISeekableAudioSource { SeekKind: not DecodedMediaSeekKind.None } seekable)
        {
            var actual = await seekable.SeekAsync(requested, cancellationToken).ConfigureAwait(false);
            if (actual < 0 || (_source.FrameCount is { } limit && actual > limit))
            {
                throw new InvalidDataException("The PCM decoder returned an invalid seek position.");
            }

            _nextFrame = actual;
            _readFailed = false;
        }
        else if (requested != _nextFrame || _readFailed)
        {
            throw new NotSupportedException("The PCM source cannot reposition its sample cursor.");
        }

        return new DecodedMediaPosition(
            Description.TimelineOrigin + MediaSampleTime.FromFrames(_nextFrame, _source.SampleRate), Selection);
    }

    /// <summary>Rejects new calls and drains the PCM source before releasing dependent owners.</summary>
    /// <returns>The shared active retirement attempt, or a later retry of unfinished prerequisites after failure.</returns>
    public ValueTask DisposeAsync()
    {
        Volatile.Write(ref _admissionClosed, true);
        return _inputOwner.DisposeAsync();
    }

    /// <summary>Creates the existing single-track metadata for callers without an original occurrence descriptor.</summary>
    /// <param name="source">The still caller-owned source supplying the actual normalized PCM format.</param>
    /// <param name="trackId">The established stable audio occurrence identity.</param>
    /// <param name="codec">The actual implemented sample or codec identity.</param>
    /// <returns>The compatible index-zero track, validated by the metadata-preserving constructor.</returns>
    private static DecodedMediaTrack CreateTrack(IAudioSource source, string trackId, string codec)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(trackId);
        ArgumentException.ThrowIfNullOrWhiteSpace(codec);
        return new DecodedMediaTrack(trackId, DecodedMediaKind.Audio, codec, true,
            NativeIndex: 0, Audio: new DecodedAudioFormat(source.SampleRate, source.Channels));
    }
}
