using System.Buffers;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Serializes one adapter and owns bounded copied samples independently of decoder buffers.</summary>
/// <remarks>
///     A successful constructor transfers decoder ownership. Audio and video have separate capacity so
///     one full stream cannot hold the decoder lock while the other needs to advance. Callers must dispose samples
///     before awaiting session shutdown. Failed or canceled seeks require a subsequent successful seek before reads.
/// </remarks>
public sealed class DecodedMediaSession : IDecodedMediaSession, IAudioAnalysisIdentityProvider,
    IVideoAnalysisIdentityProvider
{
    private readonly SemaphoreSlim _audioCapacity;
    private readonly IDecodedMediaDecoder _decoder;
    private readonly SemaphoreSlim _decoderGate = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly DecodedMediaSessionLimits _limits;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _videoCapacity;
    private bool _disposed;
    private TaskCompletionSource? _drained;
    private long _generation;
    private CancellationTokenSource _generationCancellation = new();
    private int _operations;
    private bool _positionReady = true;
    private int _samples;
    private DecodedMediaTrackSelection _selection;
    private Task? _shutdown;

    /// <summary>Validates metadata and limits before taking ownership of the adapter and its retained input.</summary>
    /// <param name="decoder">Adapter initially aligned to its selected tracks.</param>
    /// <param name="limits">Sample size and retained-count bounds, or the common defaults.</param>
    /// <exception cref="ArgumentException">Metadata, initial selection or sample limits are invalid.</exception>
    public DecodedMediaSession(IDecodedMediaDecoder decoder, DecodedMediaSessionLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(decoder);
        _limits = limits ?? new DecodedMediaSessionLimits();
        _limits.Validate();
        Description = DecodedMediaDescriptionValidation.Copy(decoder.Description, _limits);
        _selection = decoder.Selection;
        DecodedMediaDescriptionValidation.Selection(Description, _selection);
        _videoCapacity = new SemaphoreSlim(_limits.MaximumRetainedVideoSamples, _limits.MaximumRetainedVideoSamples);
        _audioCapacity = new SemaphoreSlim(_limits.MaximumRetainedAudioSamples, _limits.MaximumRetainedAudioSamples);
        _decoder = decoder;
    }

    /// <inheritdoc />
    public DecodedMediaDescription Description { get; }

    /// <inheritdoc />
    /// <remarks>The getter returns the last successfully aligned immutable selection under the session state lock.</remarks>
    /// <summary>Returns the last track selection that completed coordinated alignment successfully.</summary>
    public DecodedMediaTrackSelection Selection
    {
        get
        {
            lock (_sync)
            {
                return _selection;
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>The getter includes accepted seeks that have not yet finished aligning the decoder.</remarks>
    /// <summary>Returns the request generation advanced when a seek is accepted, before decoder alignment completes.</summary>
    public long Generation
    {
        get
        {
            lock (_sync)
            {
                return _generation;
            }
        }
    }

    /// <summary>Serializes optional identity inspection with decoding and drains it before source retirement.</summary>
    public async ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginOperation(cancellationToken);
        await _decoderGate.WaitAsync(operation.Token).ConfigureAwait(false);
        try
        {
            VerifyCurrent(operation);
            var identity = _decoder is IAudioAnalysisIdentityProvider provider
                ? await provider.GetAnalysisIdentityAsync(operation.Token).ConfigureAwait(false)
                : null;
            VerifyCurrent(operation);
            return identity;
        }
        finally
        {
            _decoderGate.Release();
        }
    }

    /// <inheritdoc />
    /// <summary>Serializes a video read and copies a current frame into independently retained, capacity-limited memory.</summary>
    /// <param name="cancellationToken">Cancels capacity admission, decoder admission or the delegated read.</param>
    /// <returns>A caller-owned sample to dispose, or null for no selected video or the end of its stream.</returns>
    /// <remarks>Superseded output is rejected before publication; disposing the returned sample releases its capacity slot.</remarks>
    public async ValueTask<DecodedVideoSample?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        using var operation = BeginOperation(cancellationToken);
        await _videoCapacity.WaitAsync(operation.Token).ConfigureAwait(false);
        var ownsCapacity = true;
        try
        {
            await _decoderGate.WaitAsync(operation.Token).ConfigureAwait(false);
            try
            {
                var track = SelectedTrack(operation, true);
                if (track is null)
                {
                    return null;
                }

                var frame = await _decoder.ReadVideoAsync(operation.Token).ConfigureAwait(false);
                VerifyCurrent(operation);
                if (frame is null)
                {
                    return null;
                }

                var format = track.Video!;
                if (frame.Image.Width != format.StoredWidth || frame.Image.Height != format.StoredHeight ||
                    frame.Duration <= TimeSpan.Zero)
                {
                    throw new InvalidDataException("The video decoder returned incompatible geometry or duration.");
                }

                var buffer = MemoryPool<byte>.Shared.Rent(frame.Image.Pixels.Length);
                try
                {
                    frame.Image.Pixels.Span.CopyTo(buffer.Memory.Span);
                    var retained = RetainSample(operation, buffer, _videoCapacity);
                    buffer = null;
                    ownsCapacity = false;
                    try
                    {
                        return new DecodedVideoSample(retained, frame.Image.Width, frame.Image.Height,
                            frame.Timestamp, frame.Duration, operation.Generation);
                    }
                    catch
                    {
                        retained.Dispose();
                        throw;
                    }
                }
                finally
                {
                    buffer?.Dispose();
                }
            }
            finally
            {
                _decoderGate.Release();
            }
        }
        finally
        {
            if (ownsCapacity)
            {
                _videoCapacity.Release();
            }
        }
    }

    /// <inheritdoc />
    /// <summary>Serializes a PCM read into independently retained memory within frame, byte and sample-count limits.</summary>
    /// <param name="maximumFrames">The positive maximum number of complete frames, within the session's configured bounds.</param>
    /// <param name="cancellationToken">Cancels capacity admission, decoder admission or the delegated read.</param>
    /// <returns>A caller-owned sample to dispose, or null for no selected audio or the end of its stream.</returns>
    /// <remarks>Superseded output is rejected before publication; disposing the returned sample releases its capacity slot.</remarks>
    public async ValueTask<DecodedAudioSample?> ReadAudioAsync(int maximumFrames,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumFrames);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumFrames, _limits.MaximumAudioFrames);
        using var operation = BeginOperation(cancellationToken);
        await _audioCapacity.WaitAsync(operation.Token).ConfigureAwait(false);
        var ownsCapacity = true;
        try
        {
            await _decoderGate.WaitAsync(operation.Token).ConfigureAwait(false);
            try
            {
                var track = SelectedTrack(operation, false);
                if (track is null)
                {
                    return null;
                }

                var format = track.Audio!;
                var count = checked(maximumFrames * format.Channels);
                if ((long)count * sizeof(float) > _limits.MaximumAudioSampleBytes)
                {
                    throw new ArgumentOutOfRangeException(nameof(maximumFrames),
                        "The request exceeds the PCM sample byte limit.");
                }

                var buffer = MemoryPool<float>.Shared.Rent(count);
                try
                {
                    var read = await _decoder.ReadAudioAsync(buffer.Memory[..count], operation.Token)
                        .ConfigureAwait(false);
                    VerifyCurrent(operation);
                    if (read.FrameCount < 0 || read.FrameCount > maximumFrames || read.StartFrame < 0)
                    {
                        throw new InvalidDataException("The audio decoder returned an invalid frame range.");
                    }

                    if (read.FrameCount == 0)
                    {
                        return null;
                    }

                    var retained = RetainSample(operation, buffer, _audioCapacity);
                    buffer = null;
                    ownsCapacity = false;
                    try
                    {
                        return new DecodedAudioSample(retained, read.StartFrame, read.FrameCount,
                            format.SampleRate, format.Channels, read.Timestamp, operation.Generation);
                    }
                    catch
                    {
                        retained.Dispose();
                        throw;
                    }
                }
                finally
                {
                    buffer?.Dispose();
                }
            }
            finally
            {
                _decoderGate.Release();
            }
        }
        finally
        {
            if (ownsCapacity)
            {
                _audioCapacity.Release();
            }
        }
    }

    /// <inheritdoc />
    /// <summary>Advances the request generation, cancels older work and serializes alignment of the requested tracks.</summary>
    /// <param name="request">A valid track selection and position at or after the source timeline origin.</param>
    /// <param name="cancellationToken">Cancels decoder admission and the delegated seek.</param>
    /// <returns>The verified aligned position, selection and successful request generation.</returns>
    /// <remarks>
    ///     Only successful current alignment publishes a selection. Failed or canceled alignment blocks reads until a
    ///     later seek succeeds.
    /// </remarks>
    public async ValueTask<DecodedMediaSeekResult> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (Description.SeekKind == DecodedMediaSeekKind.None)
        {
            throw new NotSupportedException("This decoder cannot seek.");
        }

        if (request.Position < Description.TimelineOrigin)
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }

        DecodedMediaDescriptionValidation.Selection(Description, request.Selection);
        CancellationTokenSource previous;
        DecodedMediaOperation operation;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            previous = _generationCancellation;
            _generationCancellation = new CancellationTokenSource();
            _generation++;
            _positionReady = false;
            operation = BeginOperationLocked(cancellationToken);
        }

        using (operation)
        {
            try
            {
                previous.Cancel();
            }
            finally
            {
                previous.Dispose();
            }

            await _decoderGate.WaitAsync(operation.Token).ConfigureAwait(false);
            try
            {
                VerifyCurrent(operation);
                var actual = await _decoder.SeekAsync(request, operation.Token).ConfigureAwait(false);
                if (actual is null || actual.Selection != request.Selection ||
                    actual.Position < Description.TimelineOrigin)
                {
                    throw new InvalidDataException(
                        "The decoder did not align the requested tracks to a valid position.");
                }

                lock (_sync)
                {
                    VerifyCurrentLocked(operation);
                    _selection = actual.Selection;
                    _positionReady = true;
                }

                return new DecodedMediaSeekResult(actual.Position, actual.Selection, operation.Generation);
            }
            finally
            {
                _decoderGate.Release();
            }
        }
    }

    /// <summary>Rejects new work, cancels pending operations, and returns the same complete retirement each time.</summary>
    /// <returns>Completion after all calls and sample owners retire and the decoder releases its input.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        Task drained;
        lock (_sync)
        {
            if (_shutdown is not null)
            {
                return new ValueTask(_shutdown);
            }

            _disposed = true;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            drained = _operations == 0 && _samples == 0
                ? Task.CompletedTask
                : (_drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }

        Exception? failure = null;
        try
        {
            _lifetime.Cancel();
        }
        catch (Exception error)
        {
            failure = error;
        }

        _ = FinishShutdownAsync(drained, completion, failure);
        return new ValueTask(completion.Task);
    }

    /// <summary>Serializes optional pixel-decoder identity with reads and seeks and drains it before input retirement.</summary>
    public async ValueTask<ThumbnailCacheKey?> GetVideoAnalysisIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginOperation(cancellationToken);
        await _decoderGate.WaitAsync(operation.Token).ConfigureAwait(false);
        try
        {
            VerifyCurrent(operation);
            var identity = _decoder is IVideoAnalysisIdentityProvider provider
                ? await provider.GetVideoAnalysisIdentityAsync(operation.Token).ConfigureAwait(false)
                : null;
            VerifyCurrent(operation);
            return identity;
        }
        finally
        {
            _decoderGate.Release();
        }
    }

    /// <summary>Registers one invocation and links its caller to the current generation and source lifetime.</summary>
    private DecodedMediaOperation BeginOperation(CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return BeginOperationLocked(cancellationToken);
        }
    }

    /// <summary>Registers an invocation while the session state lock is held.</summary>
    private DecodedMediaOperation BeginOperationLocked(CancellationToken cancellationToken)
    {
        var linked =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token,
                _generationCancellation.Token);
        _operations++;
        return new DecodedMediaOperation(_generation, linked, CompleteOperation);
    }

    /// <summary>Finds the aligned selected descriptor only after this invocation obtains serialized decoder access.</summary>
    private DecodedMediaTrack? SelectedTrack(DecodedMediaOperation operation, bool video)
    {
        lock (_sync)
        {
            VerifyCurrentLocked(operation);
            if (!_positionReady)
            {
                throw new InvalidOperationException("A successful coordinated seek is required before reading again.");
            }

            var id = video ? _selection.VideoTrackId : _selection.AudioTrackId;
            return id is null ? null : Description.Tracks.First(track => track.Id == id);
        }
    }

    /// <summary>Rejects canceled and superseded decoder output before handing memory to a caller.</summary>
    private void VerifyCurrent(DecodedMediaOperation operation)
    {
        lock (_sync)
        {
            VerifyCurrentLocked(operation);
        }
    }

    /// <summary>Checks generation and shutdown while the state lock is held.</summary>
    private void VerifyCurrentLocked(DecodedMediaOperation operation)
    {
        operation.Token.ThrowIfCancellationRequested();
        if (_disposed || operation.Generation != _generation)
        {
            throw new OperationCanceledException(operation.Token);
        }
    }

    /// <summary>Transfers a copied buffer and its capacity into the session's outstanding sample count.</summary>
    private DecodedMediaSampleMemory<T> RetainSample<T>(DecodedMediaOperation operation, IMemoryOwner<T> buffer,
        SemaphoreSlim capacity)
    {
        lock (_sync)
        {
            VerifyCurrentLocked(operation);
            var retained = new DecodedMediaSampleMemory<T>(buffer, () => CompleteSample(capacity));
            _samples++;
            return retained;
        }
    }

    /// <summary>Releases a retained sample's capacity before reporting its retirement.</summary>
    private void CompleteSample(SemaphoreSlim capacity)
    {
        capacity.Release();
        lock (_sync)
        {
            _samples--;
            CompleteDrainLocked();
        }
    }

    /// <summary>Reports a finished invocation after releasing its cancellation registrations.</summary>
    private void CompleteOperation()
    {
        lock (_sync)
        {
            _operations--;
            CompleteDrainLocked();
        }
    }

    /// <summary>Signals retirement only when no decoder calls or retained sample buffers remain.</summary>
    private void CompleteDrainLocked()
    {
        if (_disposed && _operations == 0 && _samples == 0)
        {
            _drained?.TrySetResult();
        }
    }

    /// <summary>Releases the adapter only after its complete dependency drain and reports all shutdown failures.</summary>
    private async Task FinishShutdownAsync(Task drained, TaskCompletionSource completion, Exception? failure)
    {
        try
        {
            await drained.ConfigureAwait(false);
            try
            {
                await _decoder.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception error)
            {
                failure = failure is null ? error : new AggregateException(failure, error);
            }

            _generationCancellation.Dispose();
            _lifetime.Dispose();
            _decoderGate.Dispose();
            _videoCapacity.Dispose();
            _audioCapacity.Dispose();
            if (failure is not null)
            {
                completion.TrySetException(failure);
            }
            else
            {
                completion.TrySetResult();
            }
        }
        catch (Exception error)
        {
            completion.TrySetException(failure is null ? error : new AggregateException(failure, error));
        }
    }
}
