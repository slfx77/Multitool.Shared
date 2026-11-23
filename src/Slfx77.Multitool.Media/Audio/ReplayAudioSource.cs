using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Adds transactional replay seeking to independently reopened, fixed-length PCM cursors.</summary>
/// <remarks>
///     Callers serialize reads, seeks, identity inspection and disposal. The factory must reopen the same immutable
///     content and interpretation at frame zero, with a new independently owned cursor on every call. Replay retains
///     only one bounded scratch block, not rendered audio. Failed reads require a successful seek before reading again.
/// </remarks>
public sealed class ReplayAudioSource : ISeekableAudioSource, IAudioAnalysisIdentityProvider
{
    /// <summary>The maximum complete frames requested or returned by one underlying read.</summary>
    public const int MaximumReadFrames = 4096;

    /// <summary>The exception-data key retaining an opening cursor whose failed disposal requires an explicit retry.</summary>
    public const string RetirementDataKey = "ReplayAudioSource.Retirement";

    /// <summary>The exception-data key preserving cleanup failure without replacing the original opening or replay error.</summary>
    public const string CleanupFailureDataKey = "ReplayAudioSource.CleanupFailure";

    private readonly Func<CancellationToken, ValueTask<IAudioSource>> _factory;
    private readonly long _frameCount;
    private readonly List<(IAudioSource Source, MediaInputOwner Owner)> _retained = [];
    private readonly float[] _scratch;
    private bool _endValidated;
    private Exception? _readFailure;
    private MediaInputOwner? _retirement;
    private IAudioSource _source;
    private MediaInputOwner _sourceOwner;

    /// <summary>Takes the validated initial cursor and allocates duration-independent replay storage.</summary>
    /// <param name="factory">The immutable input's independent cursor factory.</param>
    /// <param name="source">The validated cursor at frame zero.</param>
    private ReplayAudioSource(Func<CancellationToken, ValueTask<IAudioSource>> factory, IAudioSource source)
    {
        _factory = factory;
        _source = source;
        _sourceOwner = new MediaInputOwner(source);
        SampleRate = source.SampleRate;
        Channels = source.Channels;
        _frameCount = source.FrameCount!.Value;
        _scratch = new float[MaximumReadFrames * Channels];
    }

    /// <summary>The fixed original PCM sample rate.</summary>
    public int SampleRate { get; }

    /// <summary>The fixed original interleaved channel count.</summary>
    public int Channels { get; }

    /// <summary>The known original number of complete frames.</summary>
    public long? FrameCount => _frameCount;

    /// <summary>Seeking reconstructs the original decoder state by replaying earlier samples.</summary>
    public DecodedMediaSeekKind SeekKind => DecodedMediaSeekKind.Replay;

    /// <summary>The next frame after the last successfully completed read or seek.</summary>
    public long FramePosition { get; private set; }

    /// <summary>Forwards the actual active renderer's identity without reading samples or changing its position.</summary>
    /// <param name="cancellationToken">Cancels renderer identity work and its publication after it drains.</param>
    /// <returns>The renderer's complete identity, or null when it cannot supply one.</returns>
    /// <remarks>Replay and chunk limiting do not transform samples, so this wrapper adds no sample-altering recipe.</remarks>
    public async ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        VerifyActive(cancellationToken);
        ValidateMetadata(_source);
        var identity = _source is IAudioAnalysisIdentityProvider provider
            ? await provider.GetAnalysisIdentityAsync(cancellationToken).ConfigureAwait(false)
            : null;
        VerifyActive(cancellationToken);
        ValidateMetadata(_source);
        return identity;
    }

    /// <summary>Reads one bounded complete-frame block and verifies the declared endpoint before publishing its final samples.</summary>
    /// <param name="samples">A positive whole-frame destination; at most 4096 frames are filled.</param>
    /// <param name="cancellationToken">Cancels the actual read and publication after it drains.</param>
    /// <returns>The number of interleaved samples written, or zero after verified EOF.</returns>
    /// <exception cref="InvalidDataException">Metadata changes or actual PCM extent disagrees with the declared extent.</exception>
    /// <exception cref="InvalidOperationException">An earlier read failed and no successful seek has replaced its cursor.</exception>
    public async ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        VerifyActive(cancellationToken);
        if (samples.IsEmpty || samples.Length % Channels != 0)
        {
            throw new ArgumentException("PCM output requires a positive whole-frame buffer.", nameof(samples));
        }

        if (_readFailure is { } failure)
        {
            throw new InvalidOperationException("The replay cursor must be repositioned after a failed read.", failure);
        }

        try
        {
            ValidateMetadata(_source);
            if (FramePosition == _frameCount)
            {
                if (!_endValidated)
                {
                    await VerifyEndAsync(_source, cancellationToken).ConfigureAwait(false);
                }

                _endValidated = true;
                return 0;
            }

            var frames = (int)Math.Min(Math.Min(samples.Length / Channels, MaximumReadFrames),
                _frameCount - FramePosition);
            var count = await ReadBlockAsync(_source, samples[..(frames * Channels)], cancellationToken)
                .ConfigureAwait(false);
            var end = FramePosition + count / Channels;
            if (end == _frameCount)
            {
                await VerifyEndAsync(_source, cancellationToken).ConfigureAwait(false);
                _endValidated = true;
            }

            FramePosition = end;
            return count;
        }
        catch (Exception error)
        {
            _readFailure = error;
            throw;
        }
    }

    /// <summary>Replays a fresh cursor and commits it only after the complete requested frame is reached successfully.</summary>
    /// <param name="frameIndex">The requested frame from zero through the exclusive declared endpoint.</param>
    /// <param name="cancellationToken">Cancels opening or bounded replay without moving the original cursor.</param>
    /// <returns>The exact committed frame position.</returns>
    /// <remarks>
    ///     Failed or canceled replay leaves the original cursor usable. Failed candidate cleanup is retained by this
    ///     source. After commit, old-cursor cleanup failure is retained for disposal rather than reporting a failed seek
    ///     with an already changed position. Further seeks are rejected while a failed cursor remains retained, bounding
    ///     ownership to the active cursor and one failed cursor. Disposal retries unfinished owners through MediaInputOwner.
    /// </remarks>
    public async ValueTask<long> SeekAsync(long frameIndex, CancellationToken cancellationToken = default)
    {
        VerifyActive(cancellationToken);
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frameIndex, _frameCount);
        if (_retained.Count != 0)
        {
            throw new InvalidOperationException("A failed PCM cursor cleanup must retire before further replay seeks.");
        }

        IAudioSource? candidate = null;
        MediaInputOwner? candidateOwner = null;
        try
        {
            candidate = await _factory(cancellationToken).ConfigureAwait(false);
            if (ReferenceEquals(candidate, _source))
            {
                candidate = null;
                throw new InvalidDataException("Replay requires a new independent PCM cursor.");
            }

            if (candidate is not null)
            {
                candidateOwner = new MediaInputOwner(candidate);
            }

            cancellationToken.ThrowIfCancellationRequested();
            ValidateInitial(candidate);
            ValidateMetadata(candidate!);
            long position = 0;
            while (position < frameIndex)
            {
                var frames = (int)Math.Min(MaximumReadFrames, frameIndex - position);
                var count = await ReadBlockAsync(candidate!, _scratch.AsMemory(0, frames * Channels), cancellationToken)
                    .ConfigureAwait(false);
                position += count / Channels;
            }

            if (frameIndex == _frameCount)
            {
                await VerifyEndAsync(candidate!, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();

            var previous = _source;
            var previousOwner = _sourceOwner;
            _source = candidate!;
            _sourceOwner = candidateOwner!;
            candidate = null;
            candidateOwner = null;
            FramePosition = frameIndex;
            _readFailure = null;
            _endValidated = frameIndex == _frameCount;
            try
            {
                await previousOwner.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                _retained.Add((previous, previousOwner));
            }

            return frameIndex;
        }
        catch (Exception failure)
        {
            if (candidateOwner is not null)
            {
                try
                {
                    await candidateOwner.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanup)
                {
                    _retained.Add((candidate!, candidateOwner));
                    failure.Data[CleanupFailureDataKey] = cleanup;
                }
            }

            throw;
        }
    }

    /// <summary>Rejects new operations and retires every unfinished cursor, preserving failed owners for explicit retry.</summary>
    /// <returns>Completion after all cursors close; subsequent disposal retries only unfinished retirement.</returns>
    public ValueTask DisposeAsync()
    {
        _retirement ??= new MediaInputOwner([.. _retained.Select(item => item.Owner), _sourceOwner]);
        return _retirement.DisposeAsync();
    }

    /// <summary>Opens and owns one independent cursor, retiring it if validation or cancellation rejects admission.</summary>
    /// <param name="factory">Creates a new cursor at frame zero from identical immutable inputs on every call.</param>
    /// <param name="cancellationToken">Cancels opening and admission without abandoning pending factory work.</param>
    /// <returns>A replay source owning its initial cursor and any later unfinished cursor retirement.</returns>
    /// <exception cref="InvalidDataException">The cursor is null, lacks a known nonnegative extent or has invalid metadata.</exception>
    /// <remarks>
    ///     The factory owns partial failures before returning a cursor. If rejection cleanup fails after return, the
    ///     original exception carries its retryable owner under <see cref="RetirementDataKey" /> and the cleanup error
    ///     under <see cref="CleanupFailureDataKey" />. No sample is consumed during opening.
    /// </remarks>
    public static async ValueTask<ReplayAudioSource> OpenAsync(
        Func<CancellationToken, ValueTask<IAudioSource>> factory, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(factory);
        cancellationToken.ThrowIfCancellationRequested();
        IAudioSource? source = null;
        try
        {
            source = await factory(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            ValidateInitial(source);
            return new ReplayAudioSource(factory, source);
        }
        catch (Exception failure)
        {
            if (source is not null)
            {
                var owner = new MediaInputOwner(source);
                try
                {
                    await owner.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanup)
                {
                    failure.Data[RetirementDataKey] = owner;
                    failure.Data[CleanupFailureDataKey] = cleanup;
                }
            }

            throw;
        }
    }

    /// <summary>Reads one bounded nonempty block and rejects premature EOF, partial frames and changing metadata.</summary>
    /// <param name="source">The current or candidate exclusive PCM cursor.</param>
    /// <param name="samples">One bounded positive whole-frame destination.</param>
    /// <param name="token">Cancellation checked before reading and after the operation drains.</param>
    /// <returns>The positive complete-frame sample count.</returns>
    private async ValueTask<int> ReadBlockAsync(IAudioSource source, Memory<float> samples, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ValidateMetadata(source);
        var count = await source.ReadAsync(samples, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        ValidateMetadata(source);
        if (count <= 0 || count > samples.Length || count % Channels != 0)
        {
            throw new InvalidDataException("The PCM cursor ended early or returned an invalid complete-frame count.");
        }

        return count;
    }

    /// <summary>Requires actual EOF at the declared frame boundary without retaining an extra audio block.</summary>
    /// <param name="source">The cursor positioned at its declared endpoint.</param>
    /// <param name="token">Cancellation around the one-frame EOF probe.</param>
    /// <returns>Completion after the decoder confirms zero additional samples.</returns>
    private async ValueTask VerifyEndAsync(IAudioSource source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ValidateMetadata(source);
        var count = await source.ReadAsync(_scratch.AsMemory(0, Channels), token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        ValidateMetadata(source);
        if (count != 0)
        {
            throw new InvalidDataException("The PCM cursor exceeded its declared frame count.");
        }
    }

    /// <summary>Requires fixed valid metadata and frame-zero admission for an independently opened cursor.</summary>
    /// <param name="source">The newly returned source, not yet published.</param>
    private static void ValidateInitial(IAudioSource? source)
    {
        if (source is null || source.SampleRate <= 0 || source.Channels is < 1 or > 32 ||
            source.FrameCount is not { } frames || frames < 0 ||
            source is ISeekableAudioSource { FramePosition: not 0 })
        {
            throw new InvalidDataException("Replay requires a valid fixed-length PCM cursor at frame zero.");
        }
    }

    /// <summary>Rejects changed format or extent across cursor operations and independent reopens.</summary>
    /// <param name="source">The current or candidate renderer.</param>
    private void ValidateMetadata(IAudioSource source)
    {
        if (source.SampleRate != SampleRate || source.Channels != Channels || source.FrameCount != _frameCount)
        {
            throw new InvalidDataException("The independent PCM cursor changed its fixed metadata.");
        }
    }

    /// <summary>Rejects operations once source retirement begins or their caller has canceled.</summary>
    /// <param name="token">The operation's original cancellation token.</param>
    private void VerifyActive(CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_retirement is not null, this);
        token.ThrowIfCancellationRequested();
    }
}
