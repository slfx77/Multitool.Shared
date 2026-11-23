using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Reads an independent decoded session as bounded PCM on its original presentation timeline.</summary>
/// <remarks>
///     Construction transfers ownership only on success. Never pass a player-owned session: this cursor
///     exclusively reads and disposes it. Initial and inter-packet gaps become silence; preroll and overlaps are
///     trimmed. Timestamps are projected to the nearest sample boundary, with half frames rounded away from zero,
///     preserving frame boundaries quantized to 100 ns. Failed or canceled reads are terminal; reopen to retry.
/// </remarks>
public sealed class DecodedMediaAudioSource : IAudioSource, IAudioAnalysisIdentityProvider
{
    /// <summary>Exception data key retaining the exact independent session when failed opening cannot safely retire it.</summary>
    public const string RetainedSessionDataKey = "DecodedMediaAudioSource.RetainedSession";

    /// <summary>
    ///     Exception data key preserving the cleanup failure alongside the original opening, validation or cancellation
    ///     error.
    /// </summary>
    public const string CleanupFailureDataKey = "DecodedMediaAudioSource.CleanupFailure";

    private readonly long _generation;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly int _maximumReadFrames;
    private readonly SemaphoreSlim _reader = new(1, 1);
    private readonly DecodedMediaTrackSelection _selection;

    private readonly IDecodedMediaSession _session;
    private readonly object _state = new();
    private bool _disposed;
    private bool _ended;
    private long _position;
    private Exception? _readFailure;
    private DecodedAudioSample? _sample;
    private int _sampleOffset;
    private Int128 _samplePosition;
    private Task? _shutdown;

    /// <summary>Takes one independent session whose selected audio is already positioned for a complete scan.</summary>
    /// <param name="session">The exclusively owned session; its existing source leases remain its responsibility.</param>
    /// <param name="maximumReadFrames">One to 65,536 frames per decoder call and returned block; default 4,096.</param>
    /// <exception cref="ArgumentException">Selected supported audio or valid fixed PCM metadata is missing.</exception>
    public DecodedMediaAudioSource(IDecodedMediaSession session, int maximumReadFrames = 4096)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumReadFrames, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumReadFrames, 65536);
        var selection = session.Selection;
        var track = session.Description.Tracks.SingleOrDefault(track =>
            track.Id == selection.AudioTrackId && track.Kind == DecodedMediaKind.Audio);
        if (selection.AudioTrackId is null || track is not { IsSupported: true, Audio: { } format } ||
            format.SampleRate <= 0 || format.Channels is < 1 or > AudioWaveformEnvelope.MaximumChannels ||
            session.Description.Duration < TimeSpan.Zero)
        {
            throw new ArgumentException("A waveform requires selected supported audio with valid PCM metadata.",
                nameof(session));
        }

        SampleRate = format.SampleRate;
        Channels = format.Channels;
        AudioTrackId = selection.AudioTrackId;
        TimelineOrigin = session.Description.TimelineOrigin;
        if (session.Description.Duration is { } duration)
        {
            var frames = ProjectFrames(duration.Ticks);
            if (frames <= long.MaxValue)
            {
                FrameCount = (long)frames;
            }
        }

        _session = session;
        _selection = selection;
        _generation = session.Generation;
        _maximumReadFrames = maximumReadFrames;
    }

    /// <summary>The exact selected audio occurrence, independent of its display label.</summary>
    public string AudioTrackId { get; }

    /// <summary>The source timestamp represented by PCM frame zero.</summary>
    public TimeSpan TimelineOrigin { get; }

    /// <summary>The selected track's original PCM sample rate.</summary>
    public int SampleRate { get; }

    /// <summary>The unchanged interleaved channel count.</summary>
    public int Channels { get; }

    /// <summary>Declared presentation duration projected to frames, or null when absent or outside Int64 frame range.</summary>
    /// <remarks>A known duration includes trailing silence after audio ends; unknown duration stops at actual EOF.</remarks>
    public long? FrameCount { get; }

    /// <summary>Obtains optional decoder/dependency identity without advancing this independent PCM cursor.</summary>
    public async ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        CancellationTokenSource operation;
        lock (_state)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        }

        using (operation)
        {
            await _reader.WaitAsync(operation.Token).ConfigureAwait(false);
            try
            {
                Validate(operation.Token);
                var identity = _session is IAudioAnalysisIdentityProvider provider
                    ? await provider.GetAnalysisIdentityAsync(operation.Token).ConfigureAwait(false)
                    : null;
                Validate(operation.Token);
                return identity;
            }
            finally
            {
                _reader.Release();
            }
        }
    }

    /// <summary>Returns complete frames, retaining at most one decoded sample and filling gaps in bounded chunks.</summary>
    /// <param name="samples">Caller-owned output with positive length divisible by Channels.</param>
    /// <param name="cancellationToken">Cancels admission, decoding and filling without releasing an active decoder.</param>
    /// <returns>Samples written, at most maximumReadFrames times Channels; zero denotes actual or declared EOF.</returns>
    /// <exception cref="InvalidDataException">The decoder changes selection, generation or its fixed PCM format.</exception>
    public async ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        if (samples.Length == 0 || samples.Length % Channels != 0)
        {
            throw new ArgumentException("Audio output requires a positive complete-frame buffer.", nameof(samples));
        }

        CancellationTokenSource operation;
        lock (_state)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        }

        using (operation)
        {
            var token = operation.Token;
            await _reader.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (_readFailure is { } failure)
                {
                    throw new InvalidOperationException("The failed audio cursor must be reopened.", failure);
                }

                var limit = Math.Min(samples.Length / Channels, _maximumReadFrames);
                if (FrameCount is { } total)
                {
                    limit = (int)Math.Min(limit, total - _position);
                }

                var written = 0;
                while (written < limit)
                {
                    Validate(token);
                    if (_sample is null && !_ended)
                    {
                        _sample = await _session.ReadAudioAsync(_maximumReadFrames, token).ConfigureAwait(false);
                        Validate(token);
                        if (_sample is null)
                        {
                            _ended = true;
                        }
                        else
                        {
                            if (_sample.Generation != _generation || _sample.Channels != Channels ||
                                _sample.SampleRate != SampleRate || _sample.FrameCount > _maximumReadFrames)
                            {
                                throw new InvalidDataException(
                                    "Decoded audio changed its bounded PCM format or generation.");
                            }

                            _samplePosition = ProjectFrames((Int128)_sample.Timestamp.Ticks - TimelineOrigin.Ticks);
                            _sampleOffset = 0;
                        }
                    }

                    if (_sample is null)
                    {
                        if (FrameCount is null)
                        {
                            break;
                        }

                        FillSilence(samples, written, limit - written);
                        written = limit;
                        break;
                    }

                    var sampleFrame = _samplePosition + _sampleOffset;
                    if (sampleFrame < _position)
                    {
                        _sampleOffset += (int)Int128.Min(_sample.FrameCount - _sampleOffset, _position - sampleFrame);
                        if (_sampleOffset == _sample.FrameCount)
                        {
                            await ReleaseSampleAsync().ConfigureAwait(false);
                            continue;
                        }

                        sampleFrame = _samplePosition + _sampleOffset;
                    }

                    if (sampleFrame > _position)
                    {
                        var count = (int)Int128.Min(limit - written, sampleFrame - _position);
                        FillSilence(samples, written, count);
                        written += count;
                        continue;
                    }

                    var frames = Math.Min(limit - written, _sample.FrameCount - _sampleOffset);
                    _sample.Samples.Slice(_sampleOffset * Channels, frames * Channels)
                        .CopyTo(samples.Slice(written * Channels, frames * Channels));
                    _position = checked(_position + frames);
                    _sampleOffset += frames;
                    written += frames;
                    if (_sampleOffset == _sample.FrameCount)
                    {
                        await ReleaseSampleAsync().ConfigureAwait(false);
                    }
                }

                Validate(token);
                return written * Channels;
            }
            catch (Exception failure)
            {
                _readFailure ??= failure;
                throw;
            }
            finally
            {
                _reader.Release();
            }
        }
    }

    /// <summary>Cancels reads, drains even noncooperative decoding, and retires sample ownership before its session.</summary>
    /// <returns>The same retirement task; failed cleanup retains the session for explicit failure handling.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_state)
        {
            if (_shutdown is not null)
            {
                return new ValueTask(_shutdown);
            }

            _disposed = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
        }

        _ = RetireAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>
    ///     Opens and owns an independent waveform cursor for one verified audio occurrence on the original source
    ///     timeline.
    /// </summary>
    /// <param name="openSource">Creates a fresh owning session, never a player-owned or already consumed session.</param>
    /// <param name="expected">The original all-track source description, snapshotted before opening.</param>
    /// <param name="audioTrackId">The exact supported audio occurrence to scan.</param>
    /// <param name="cancellationToken">Cancels opening and alignment; acquired ownership still drains before failure returns.</param>
    /// <returns>A bounded owning PCM cursor; its caller must dispose it after generation or cancellation.</returns>
    /// <exception cref="InvalidDataException">
    ///     An independent source, format, selection or generation differs from its expected
    ///     identity.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     Requested audio is unavailable, cannot be selected, or cannot reach source
    ///     origin.
    /// </exception>
    /// <remarks>
    ///     Seekable sessions disable video and align at origin. A nonseekable fresh session can scan only its
    ///     initially selected audio and retains any initial video selection without reading video. Failed cleanup leaves
    ///     the exact session and cleanup exception in the original error's data under the public retention keys.
    /// </remarks>
    public static async ValueTask<IAudioSource> OpenAsync(
        Func<CancellationToken, ValueTask<IDecodedMediaSession>> openSource, DecodedMediaDescription expected,
        string audioTrackId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentException.ThrowIfNullOrWhiteSpace(audioTrackId);
        cancellationToken.ThrowIfCancellationRequested();
        var limits = new DecodedMediaSessionLimits
        {
            MaximumAudioSampleBytes = int.MaxValue, MaximumVideoSampleBytes = int.MaxValue
        };
        var source = DecodedMediaDescriptionValidation.Copy(expected, limits);
        IDecodedMediaSession? session = null;
        try
        {
            session = await openSource(cancellationToken).ConfigureAwait(false)
                      ?? throw new InvalidDataException("The independent waveform factory returned no session.");
            cancellationToken.ThrowIfCancellationRequested();
            var actual = DecodedMediaDescriptionValidation.Copy(session.Description, limits);
            DecodedMediaSourceEquivalence.RequireSameSource(source, actual);
            if (!actual.Tracks.Any(track =>
                    track.Id == audioTrackId && track.Kind == DecodedMediaKind.Audio && track.IsSupported))
            {
                throw new NotSupportedException("The requested waveform audio occurrence is unavailable.");
            }

            var selected = session.Selection;
            var generation = session.Generation;
            DecodedMediaDescriptionValidation.Selection(actual, selected);
            if (actual.SeekKind != DecodedMediaSeekKind.None)
            {
                selected = new DecodedMediaTrackSelection(null, audioTrackId);
                var aligned = await session
                    .SeekAsync(new DecodedMediaSeekRequest(source.TimelineOrigin, selected), cancellationToken)
                    .ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (aligned is null || aligned.Selection != selected)
                {
                    throw new InvalidDataException("The waveform seek selected a different audio occurrence.");
                }

                if (aligned.Position > source.TimelineOrigin)
                {
                    throw new NotSupportedException(
                        "The independent decoder cannot align a complete waveform at source origin.");
                }

                generation = aligned.Generation;
            }
            else if (selected.AudioTrackId != audioTrackId)
            {
                throw new NotSupportedException(
                    "A nonseekable waveform source can scan only its initially selected audio.");
            }

            DecodedMediaSourceEquivalence.RequireSameSource(source,
                DecodedMediaDescriptionValidation.Copy(session.Description, limits));
            cancellationToken.ThrowIfCancellationRequested();
            if (session.Generation != generation || session.Selection != selected)
            {
                throw new InvalidDataException(
                    "The independent waveform session changed selection or generation during opening.");
            }

            return new DecodedMediaAudioSource(session);
        }
        catch (Exception failure)
        {
            if (session is not null)
            {
                try
                {
                    await session.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanup)
                {
                    failure.Data[RetainedSessionDataKey] = session;
                    failure.Data[CleanupFailureDataKey] = cleanup;
                }
            }

            throw;
        }
    }

    /// <summary>Projects signed timestamps without overflowing TimeSpan subtraction or accumulating per-block rounding.</summary>
    private Int128 ProjectFrames(Int128 ticks)
    {
        var numerator = ticks * SampleRate;
        var half = TimeSpan.TicksPerSecond / 2;
        return numerator >= 0
            ? (numerator + half) / TimeSpan.TicksPerSecond
            : -((-numerator + half) / TimeSpan.TicksPerSecond);
    }

    /// <summary>Rejects external decoder mutation even when a retained sample can satisfy the current read.</summary>
    private void Validate(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_session.Generation != _generation || _session.Selection != _selection)
        {
            throw new InvalidDataException("An independent waveform session changed selection or generation.");
        }
    }

    /// <summary>Writes only the requested complete frames; a long timeline gap never allocates its full extent.</summary>
    private void FillSilence(Memory<float> destination, int offset, int frames)
    {
        destination.Span.Slice(offset * Channels, frames * Channels).Clear();
        _position = checked(_position + frames);
    }

    /// <summary>Releases the current sample before requesting another or retiring its session prerequisite.</summary>
    private async ValueTask ReleaseSampleAsync()
    {
        if (_sample is null)
        {
            return;
        }

        await _sample.DisposeAsync().ConfigureAwait(false);
        _sample = null;
    }

    /// <summary>Drains the read gate despite cancellation callback failure and preserves failed prerequisites.</summary>
    private async Task RetireAsync(TaskCompletionSource completion)
    {
        Exception? failure = null;
        try
        {
            _lifetime.Cancel();
        }
        catch (Exception error)
        {
            failure = error;
        }

        await _reader.WaitAsync().ConfigureAwait(false);
        try
        {
            await ReleaseSampleAsync().ConfigureAwait(false);
            await _session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure = failure is null ? error : new AggregateException(failure, error);
        }
        finally
        {
            _lifetime.Dispose();
            _reader.Release();
        }

        if (failure is null)
        {
            completion.TrySetResult();
        }
        else
        {
            completion.TrySetException(failure);
        }
    }
}
