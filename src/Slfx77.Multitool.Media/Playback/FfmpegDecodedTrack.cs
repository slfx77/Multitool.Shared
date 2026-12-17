using System.Collections;
using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Owns one selected FFmpeg track with bounded metadata and a single verified raw packet per demand.</summary>
/// <remarks>
///     The borrowed immutable input must remain alive until disposal finishes. Tracks use separate processes,
///     so a serialized caller never needs to drain another media kind to unblock this one. There is no background raw
///     buffer or total-playback deadline; only active header/packet/read demand has a thirty-second deadline.
/// </remarks>
internal sealed class FfmpegDecodedTrack : IAsyncDisposable
{
    private static readonly TimeSpan DemandTimeout = TimeSpan.FromSeconds(30);
    private readonly CancellationToken _callerCancellation;
    private readonly Lock _gate = new();

    private readonly TaskCompletionSource<FfmpegFrameHashHeader> _headerReady =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly CancellationTokenSource _lifetime;
    private readonly CancellationToken _lifetimeToken;

    private readonly Channel<FfmpegFrameHashPacket> _metadata = Channel.CreateBounded<FfmpegFrameHashPacket>(
        new BoundedChannelOptions(2)
        {
            SingleWriter = true, SingleReader = true, FullMode = BoundedChannelFullMode.Wait,
            AllowSynchronousContinuations = false
        });

    private readonly FfmpegFrameHashParser _parser;
    private readonly FfmpegMediaProbeTrack _track;
    private Task<FfmpegDecodedPacket?>? _activeRead;
    private Task? _disposal;
    private bool _ended;
    private ExceptionDispatchInfo? _failure;
    private FfmpegDecodedPacket? _pending;
    private StreamingMediaProcess? _process;

    /// <summary>Reserves the bounded packet metadata channel and the input's lifetime cancellation.</summary>
    /// <param name="track">The exact selected source stream.</param>
    /// <param name="maximumPacketBytes">The admitted raw sample budget.</param>
    /// <param name="cancellationToken">The original cursor lifetime token.</param>
    private FfmpegDecodedTrack(FfmpegMediaProbeTrack track, int maximumPacketBytes, CancellationToken cancellationToken)
    {
        _track = track;
        _callerCancellation = cancellationToken;
        _lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _lifetimeToken = _lifetime.Token;
        _parser = new FfmpegFrameHashParser(maximumPacketBytes, OnHeaderAsync, OnPacketAsync);
        ObserveFault(_headerReady.Task);
        ObserveFault(_metadata.Reader.Completion);
    }

    /// <summary>The actual decoded header, available after successful OpenAsync even when the valid stream is empty.</summary>
    internal FfmpegFrameHashHeader Header => _headerReady.Task.GetAwaiter().GetResult();

    /// <summary>Shares complete cursor retirement across concurrent disposal callers.</summary>
    /// <returns>Completion after active demand, native process and metadata callbacks have released the borrowed input.</returns>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposal is null || _disposal.IsFaulted || _disposal.IsCanceled)
            {
                _disposal = DisposeCoreAsync();
            }

            return new ValueTask(_disposal);
        }
    }

    /// <summary>Starts one selected decoder and verifies its first packet before claiming that the stream is available.</summary>
    /// <param name="ffmpegPath">The caller-selected executable.</param>
    /// <param name="inputPath">The borrowed immutable absolute local input path.</param>
    /// <param name="track">The selected original stream, including declared PCM layout when applicable.</param>
    /// <param name="maximumPacketBytes">The maximum allocation for a single raw packet.</param>
    /// <param name="cancellationToken">Lifetime cancellation, retained through all later reads.</param>
    /// <returns>A cursor retaining its primed packet; the first ReadAsync returns that exact packet.</returns>
    /// <exception cref="FfmpegDecoderUnavailableException">
    ///     FFmpeg explicitly reports the selected decoder absent before any
    ///     protocol data.
    /// </exception>
    /// <exception cref="InvalidDataException">Input, timing, geometry or byte/hash association is malformed.</exception>
    /// <exception cref="OperationCanceledException">The original caller cancels; native ownership is drained before return.</exception>
    internal static async Task<FfmpegDecodedTrack> OpenAsync(string ffmpegPath, string inputPath,
        FfmpegMediaProbeTrack track, int maximumPacketBytes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var command = FfmpegDecodedTrackCommand.Create(ffmpegPath, inputPath, track, maximumPacketBytes);
        var owner = new FfmpegDecodedTrack(track, maximumPacketBytes, cancellationToken);
        try
        {
            owner._process = await StreamingMediaProcess.StartAsync(command,
                new StreamingMediaProcessOptions(readTimeout: DemandTimeout, diagnosticName: "FFmpeg decoded track"),
                consumeStandardError: owner.ConsumeMetadataAsync, completeStandardError: owner.CompleteMetadataAsync,
                cancellationToken: owner._lifetimeToken).ConfigureAwait(false);
            ObserveFault(owner.ObserveMetadataCompletionAsync(owner._process.StandardErrorCompletion));
            _ = await owner._headerReady.Task.WaitAsync(DemandTimeout, cancellationToken).ConfigureAwait(false);
            owner._pending = await owner.ReadCoreAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return owner;
        }
        catch (Exception failure)
        {
            if (owner._process is null &&
                failure.Data["StreamingMediaProcess.Retirement"] is StreamingMediaProcess partialProcess)
            {
                owner._process = partialProcess;
            }

            await owner.CleanupPreservingFailureAsync(failure).ConfigureAwait(false);
            ExceptionDispatchInfo.Capture(owner.Classify(owner.RestoreCancellation(failure, cancellationToken)))
                .Throw();
            throw;
        }
    }

    /// <summary>Returns the primed packet or reads one subsequent independently owned packet with exact source timing.</summary>
    /// <param name="cancellationToken">Canceling active demand aborts this decoder and preserves the caller token.</param>
    /// <returns>One verified packet, or null only after metadata, raw EOF and successful process completion agree.</returns>
    /// <exception cref="InvalidOperationException">Another packet read is pending.</exception>
    /// <exception cref="ObjectDisposedException">The cursor is retiring.</exception>
    internal ValueTask<FfmpegDecodedPacket?> ReadAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _callerCancellation.ThrowIfCancellationRequested();
            _failure?.Throw();
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            if (_activeRead is { IsCompleted: false })
            {
                throw new InvalidOperationException("Only one decoded track read may be pending.");
            }

            _activeRead = ReadGuardedAsync(cancellationToken);
            return new ValueTask<FfmpegDecodedPacket?>(_activeRead);
        }
    }

    /// <summary>Publishes the tracked read before running callbacks and drains the process when active demand fails.</summary>
    /// <param name="cancellationToken">The public read token.</param>
    /// <returns>The pending or freshly decoded packet.</returns>
    private async Task<FfmpegDecodedPacket?> ReadGuardedAsync(CancellationToken cancellationToken)
    {
        await Task.Yield();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _lifetimeToken.ThrowIfCancellationRequested();
            if (_pending is { } pending)
            {
                _pending = null;
                return pending;
            }

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeToken);
            return await ReadCoreAsync(linked.Token).ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            await AbortPreservingFailureAsync(failure).ConfigureAwait(false);
            var actual = Classify(RestoreCancellation(failure, cancellationToken));
            lock (_gate)
            {
                _failure = ExceptionDispatchInfo.Capture(actual);
            }

            ExceptionDispatchInfo.Capture(actual).Throw();
            throw;
        }
    }

    /// <summary>Pairs metadata-first delivery with an exact bounded raw read, never allocating an interleaving buffer.</summary>
    /// <param name="token">Active demand and cursor lifetime cancellation.</param>
    /// <returns>A verified owned packet or fully validated EOF.</returns>
    private async Task<FfmpegDecodedPacket?> ReadCoreAsync(CancellationToken token)
    {
        if (_ended)
        {
            return null;
        }

        if (!await _metadata.Reader.WaitToReadAsync(token).AsTask().WaitAsync(DemandTimeout, token)
                .ConfigureAwait(false))
        {
            var terminal = new byte[1];
            if (await _process!.StandardOutput.ReadAsync(terminal, token).ConfigureAwait(false) != 0)
            {
                throw new InvalidDataException("FFmpeg raw bytes remain after framehash metadata EOF.");
            }

            await _process.CompleteAsync(token).ConfigureAwait(false);
            _ended = true;
            return null;
        }

        if (!_metadata.Reader.TryRead(out var metadata))
        {
            throw new InvalidOperationException("Decoded packet metadata has another consumer.");
        }

        ValidatePacket(metadata);
        var bytes = new byte[metadata.ByteCount];
        try
        {
            await _process!.StandardOutput.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
        }
        catch (EndOfStreamException failure)
        {
            throw new InvalidDataException("FFmpeg raw packet is truncated before its declared byte count.", failure);
        }

        metadata.VerifyPayload(bytes);
        token.ThrowIfCancellationRequested();
        return new FfmpegDecodedPacket(metadata, bytes);
    }

    /// <summary>
    ///     Verifies the selected media kind and PCM rate, retaining actual video dimensions after native display
    ///     transforms.
    /// </summary>
    /// <param name="header">The fully admitted framehash header.</param>
    /// <param name="token">The process callback's cancellation token.</param>
    /// <returns>Immediate completion after publishing one immutable header.</returns>
    private ValueTask OnHeaderAsync(FfmpegFrameHashHeader header, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (header.MediaType != _track.CodecType ||
            (_track.CodecType == "audio" && header.SampleRate != _track.SampleRate))
        {
            throw new InvalidDataException("FFmpeg decoded stream format differs from the selected source metadata.");
        }

        if (!_headerReady.TrySetResult(header))
        {
            throw new InvalidDataException("FFmpeg published a second decoded stream header.");
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Applies two-packet backpressure before FFmpeg writes the corresponding raw payload.</summary>
    /// <param name="packet">The exact bounded metadata association.</param>
    /// <param name="token">The process-owned callback token, canceled during retirement.</param>
    /// <returns>Completion after the bounded channel admits this packet.</returns>
    private ValueTask OnPacketAsync(FfmpegFrameHashPacket packet, CancellationToken token)
    {
        return _metadata.Writer.WriteAsync(packet, token);
    }

    /// <summary>Fails all waiters if malformed metadata or publication cancellation terminates the parser.</summary>
    /// <param name="chunk">Borrowed bounded stderr text.</param>
    /// <param name="token">The process callback lifetime.</param>
    /// <returns>Completion after the incremental parser and its bounded callbacks return.</returns>
    private async ValueTask ConsumeMetadataAsync(ReadOnlyMemory<char> chunk, CancellationToken token)
    {
        try
        {
            await _parser.AppendAsync(chunk, token).ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            FailMetadata(failure);
            throw;
        }
    }

    /// <summary>Closes the metadata channel only after complete protocol EOF; incomplete headers also release opening waiters.</summary>
    /// <param name="token">The process callback lifetime.</param>
    /// <returns>Immediate completion after strict EOF admission.</returns>
    private ValueTask CompleteMetadataAsync(CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            _parser.Complete();
            _metadata.Writer.TryComplete();
            return ValueTask.CompletedTask;
        }
        catch (Exception failure)
        {
            FailMetadata(failure);
            throw;
        }
    }

    /// <summary>Checks PCM packet duration against its actual complete interleaved frames using exact rational arithmetic.</summary>
    /// <param name="packet">The admitted packet whose raw data has not yet been allocated.</param>
    private void ValidatePacket(FfmpegFrameHashPacket packet)
    {
        if (_track.CodecType != "audio")
        {
            return;
        }

        var bytesPerFrame = checked((long)_track.Channels!.Value * sizeof(float));
        if (packet.ByteCount % bytesPerFrame != 0 ||
            (Int128)packet.Duration * packet.Header.TimeBaseNumerator * _track.SampleRate!.Value !=
            (Int128)(packet.ByteCount / bytesPerFrame) * packet.Header.TimeBaseDenominator)
        {
            throw new InvalidDataException("FFmpeg PCM byte count and exact sample duration disagree.");
        }
    }

    /// <summary>Completes both opening and packet waiters with the same failure.</summary>
    /// <param name="failure">The original parser, callback or shutdown error.</param>
    private void FailMetadata(Exception failure)
    {
        _headerReady.TrySetException(failure);
        _metadata.Writer.TryComplete(failure);
    }

    /// <summary>Releases header and packet waiters when a native stderr read fails before either parser callback can run.</summary>
    /// <param name="completion">The process owner's actual stderr drain completion.</param>
    /// <returns>Completion after any original drain failure is propagated to metadata waiters.</returns>
    private async Task ObserveMetadataCompletionAsync(Task completion)
    {
        try
        {
            await completion.ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            FailMetadata(failure);
        }
    }

    /// <summary>
    ///     Classifies explicit decoder or transport absence only before protocol data, preserving malformed-input and
    ///     retirement failures.
    /// </summary>
    /// <param name="failure">The actual opening or read failure.</param>
    /// <returns>The original error or a narrowly classified unavailable-decoder error.</returns>
    private Exception Classify(Exception failure)
    {
        if (failure is OperationCanceledException || failure.Data.Contains("FfmpegDecodedTrack.Retirement") ||
            _parser.HasProtocolData || _process is null)
        {
            return failure;
        }

        if (FfmpegDecodedTrackCommand.IsDecoderUnavailable(_process.StandardError, _track))
        {
            return new FfmpegDecoderUnavailableException(_track.StreamIndex, _track.CodecName, failure,
                standardError: _process.StandardError);
        }

        return FfmpegDecodedTrackCommand.TryGetUnavailableTransport(_process.StandardError, _track, out var capability)
            ? new FfmpegDecoderUnavailableException(_track.StreamIndex, _track.CodecName, failure, capability,
                _process.StandardError)
            : failure;
    }

    /// <summary>
    ///     Restores a public cancellation token without losing failed-retirement ownership attached to the original
    ///     error.
    /// </summary>
    /// <param name="failure">The original processing or linked-token failure.</param>
    /// <param name="readToken">The public operation token.</param>
    /// <returns>The original error or an equivalent cancellation carrying all ownership data.</returns>
    private Exception RestoreCancellation(Exception failure, CancellationToken readToken)
    {
        var token = _callerCancellation.IsCancellationRequested ? _callerCancellation : readToken;
        if (!token.IsCancellationRequested ||
            (failure is OperationCanceledException canceled && canceled.CancellationToken == token))
        {
            return failure;
        }

        var restored = new OperationCanceledException(failure.Message, failure, token);
        foreach (DictionaryEntry entry in failure.Data)
        {
            restored.Data[entry.Key] = entry.Value;
        }

        return restored;
    }

    /// <summary>Cancels demand before draining process callbacks, then releases pending metadata and packet memory.</summary>
    /// <returns>Completion after every owned task is terminal.</returns>
    private async Task DisposeCoreAsync()
    {
        await Task.Yield();
        await _lifetime.CancelAsync().ConfigureAwait(false);
        FailMetadata(new OperationCanceledException(_lifetimeToken));
        if (_process is not null)
        {
            await _process.DisposeAsync().ConfigureAwait(false);
        }

        Task<FfmpegDecodedPacket?>? active;
        lock (_gate)
        {
            active = _activeRead;
        }

        if (active is not null)
        {
            try
            {
                await active.ConfigureAwait(false);
            }
            catch
            {
                /* The completed failed or canceled read no longer retains a raw destination buffer. */
            }
        }

        _pending = null;
        while (_metadata.Reader.TryRead(out _))
        {
        }

        _lifetime.Dispose();
    }

    /// <summary>Aborts native work from inside an active read without awaiting that read's own cursor disposal task.</summary>
    /// <param name="failure">The primary failure that must survive a cleanup error.</param>
    /// <returns>Completion after the process drain attempt.</returns>
    private async Task AbortPreservingFailureAsync(Exception failure)
    {
        try
        {
            await _lifetime.CancelAsync().ConfigureAwait(false);
            FailMetadata(failure);
            if (_process is not null)
            {
                await _process.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception cleanup)
        {
            failure.Data["FfmpegDecodedTrack.CleanupFailure"] = cleanup;
            failure.Data["FfmpegDecodedTrack.Retirement"] = this;
        }
    }

    /// <summary>Preserves an opening error if cursor retirement itself fails.</summary>
    /// <param name="failure">The original opening or priming error.</param>
    /// <returns>Completion after the complete cursor retirement attempt.</returns>
    private async Task CleanupPreservingFailureAsync(Exception failure)
    {
        try
        {
            await DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception cleanup)
        {
            failure.Data["FfmpegDecodedTrack.CleanupFailure"] = cleanup;
            failure.Data["FfmpegDecodedTrack.Retirement"] = this;
        }
    }

    /// <summary>Observes terminal waiter faults even if another lifetime path already consumed the primary error.</summary>
    /// <param name="task">A bounded channel or header completion task.</param>
    private static void ObserveFault(Task task)
    {
        _ = task.ContinueWith(completed => { _ = completed.Exception; },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously | TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }
}
