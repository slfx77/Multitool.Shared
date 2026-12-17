using System.Buffers.Binary;
using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Reads adapter-identified PCM into complete interleaved frames with bounded memory.</summary>
/// <remarks>
///     The stream starts at the first sample; it need not seek. Fixed-length reads never consume bytes beyond the
///     declared range. Explicit streaming sources discover their length only at whole-frame EOF and cannot seek.
///     Reading and disposal are serialized. A failed or canceled underlying read is terminal
///     because a forward-only stream may already have consumed part of a frame. Reopen such a source to retry;
///     a fixed-length seekable source can recover through an explicit successful seek to a complete sample frame.
///     The caller owns the stream until construction succeeds, then this source owns it unless leaveOpen is set.
/// </remarks>
public sealed class PcmStreamAudioSource : ISeekableAudioSource
{
    /// <summary>The maximum encoded working buffer, independent of source duration and caller buffer size.</summary>
    public const int MaximumBufferBytes = 64 * 1024;

    private readonly long _dataOrigin;
    private readonly byte[] _encoded;
    private readonly PcmSampleEncoding _encoding;
    private readonly int _frameBytes;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly bool _leaveOpen;
    private readonly int _sampleBytes;

    private readonly Stream _stream;
    private readonly bool _streaming;
    private ExceptionDispatchInfo? _disposeFailure;
    private bool _disposed;
    private long _frameCount;
    private int _pendingBytes;
    private Exception? _readFailure;
    private long _remainingFrames;
    private long _streamedFrames;

    /// <summary>Accepts a readable stream positioned at a validated, tightly packed PCM range.</summary>
    /// <param name="stream">The independently owned stream, already positioned by its container adapter.</param>
    /// <param name="sampleRate">Positive frames per second.</param>
    /// <param name="channels">One to 32 interleaved channels, retaining their original order.</param>
    /// <param name="encoding">The complete sample-container interpretation; no format guessing occurs.</param>
    /// <param name="byteLength">Nonnegative data length containing only complete frames.</param>
    /// <param name="leaveOpen">Whether the caller retains stream disposal ownership.</param>
    /// <exception cref="ArgumentException">The stream cannot read or the range contains an incomplete frame.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Metadata or the encoding is unsupported.</exception>
    public PcmStreamAudioSource(Stream stream, int sampleRate, int channels,
        PcmSampleEncoding encoding, long byteLength, bool leaveOpen = false)
        : this(stream, sampleRate, channels, encoding, (long?)byteLength, leaveOpen)
    {
    }

    /// <summary>Validates metadata before allocating the shared working buffer or accepting stream ownership.</summary>
    /// <param name="stream">The readable source, borrowed until construction succeeds.</param>
    /// <param name="sampleRate">Positive PCM frame rate.</param>
    /// <param name="channels">The preserved interleaved channel count.</param>
    /// <param name="encoding">The exact sample representation.</param>
    /// <param name="byteLength">A validated fixed range, or null for explicit forward-only streaming.</param>
    /// <param name="leaveOpen">Whether the caller keeps disposal ownership.</param>
    private PcmStreamAudioSource(Stream stream, int sampleRate, int channels,
        PcmSampleEncoding encoding, long? byteLength, bool leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("PCM input must be readable.", nameof(stream));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channels, 32);
        if (byteLength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(byteLength));
        }

        _sampleBytes = encoding switch
        {
            PcmSampleEncoding.Unsigned8 => 1,
            PcmSampleEncoding.Signed16LittleEndian => 2,
            PcmSampleEncoding.Signed24LittleEndian => 3,
            PcmSampleEncoding.Signed32LittleEndian or PcmSampleEncoding.Float32LittleEndian => 4,
            PcmSampleEncoding.Float64LittleEndian => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(encoding))
        };
        _frameBytes = _sampleBytes * channels;
        if (byteLength is { } length && length % _frameBytes != 0)
        {
            throw new ArgumentException("PCM data must contain complete interleaved frames.", nameof(byteLength));
        }

        _encoded = new byte[MaximumBufferBytes - MaximumBufferBytes % _frameBytes];
        _streaming = byteLength is null;
        SeekKind = !_streaming && stream.CanSeek ? DecodedMediaSeekKind.Indexed : DecodedMediaSeekKind.None;
        _dataOrigin = !_streaming && stream.CanSeek ? stream.Position : 0;
        _stream = stream;
        _encoding = encoding;
        _leaveOpen = leaveOpen;
        SampleRate = sampleRate;
        Channels = channels;
        _frameCount = byteLength / _frameBytes ?? -1;
        _remainingFrames = _frameCount;
    }

    /// <summary>The declared frame rate; it does not change during reading.</summary>
    public int SampleRate { get; }

    /// <summary>The preserved number of interleaved channels.</summary>
    public int Channels { get; }

    /// <summary>The fixed range's frame count, or null for streaming input until aligned actual EOF is observed.</summary>
    public long? FrameCount
    {
        get
        {
            var count = Interlocked.Read(ref _frameCount);
            return count < 0 ? null : count;
        }
    }

    /// <summary>Indexed positioning for a seekable fixed range; explicit streaming sources always report None.</summary>
    public DecodedMediaSeekKind SeekKind { get; }

    /// <summary>The next complete frame after the last successful read or seek.</summary>
    public long FramePosition => _streaming
        ? Interlocked.Read(ref _streamedFrames)
        : FrameCount!.Value - Interlocked.Read(ref _remainingFrames);

    /// <summary>Seeks within the captured PCM range without decoding or allocating intervening samples.</summary>
    /// <param name="frameIndex">A complete frame from zero through the exclusive end of the range.</param>
    /// <param name="cancellationToken">Cancels before seeking; an accepted cursor change completes synchronously.</param>
    /// <returns>The exact next frame index.</returns>
    /// <exception cref="NotSupportedException">The source uses streaming mode or its original stream is forward-only.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the captured data range.</exception>
    /// <exception cref="ObjectDisposedException">The source is already disposed.</exception>
    /// <remarks>
    ///     A successful seek also recovers a partial failed read. Failed underlying positioning leaves further reads
    ///     unavailable until another seek succeeds.
    /// </remarks>
    public async ValueTask<long> SeekAsync(long frameIndex, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        if (!_streaming)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(frameIndex, FrameCount!.Value);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (SeekKind == DecodedMediaSeekKind.None)
            {
                throw new NotSupportedException("The PCM source cannot seek.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            var position = checked(_dataOrigin + checked(frameIndex * _frameBytes));
            try
            {
                _stream.Position = position;
                _remainingFrames = Interlocked.Read(ref _frameCount) - frameIndex;
                _readFailure = null;
                return frameIndex;
            }
            catch (Exception error)
            {
                _readFailure = error;
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reads at most one fixed-size encoded block and returns complete frames without clipping float samples.</summary>
    /// <param name="samples">Caller-owned memory with positive length divisible by Channels.</param>
    /// <param name="cancellationToken">Cancels gate admission, stream reading or conversion.</param>
    /// <returns>The sample count, or zero at the declared endpoint or verified whole-frame streaming EOF.</returns>
    /// <exception cref="EndOfStreamException">The stream ends before its declared range or within a streaming frame.</exception>
    /// <exception cref="InvalidOperationException">An earlier underlying read failed or was canceled.</exception>
    /// <exception cref="ObjectDisposedException">The source has been disposed.</exception>
    public async ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        if (samples.Length == 0 || samples.Length % Channels != 0)
        {
            throw new ArgumentException("PCM output requires a positive whole-frame buffer.", nameof(samples));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_readFailure is { } failure)
            {
                throw new InvalidOperationException("A failed PCM source must be reopened before reading.", failure);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var maximumFrames = Math.Min(samples.Length / Channels, _encoded.Length / _frameBytes);
            var frames = _streaming ? maximumFrames : (int)Math.Min(_remainingFrames, maximumFrames);
            if (frames == 0)
            {
                return 0;
            }

            try
            {
                if (_streaming)
                {
                    return await ReadStreamingAsync(samples[..(frames * Channels)], cancellationToken)
                        .ConfigureAwait(false);
                }

                await _stream.ReadExactlyAsync(_encoded.AsMemory(0, frames * _frameBytes), cancellationToken)
                    .ConfigureAwait(false);
                Decode(samples.Span[..(frames * Channels)], cancellationToken);
                _remainingFrames -= frames;
                return frames * Channels;
            }
            catch (Exception error)
            {
                _readFailure = error;
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    ///     Waits for an active read and releases the owned stream once; repeated callers also observe any retained
    ///     failure.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                _disposeFailure?.Throw();
                return;
            }

            _disposed = true;
            try
            {
                if (!_leaveOpen)
                {
                    await _stream.DisposeAsync().ConfigureAwait(false);
                }
            }
            catch (Exception failure)
            {
                _disposeFailure = ExceptionDispatchInfo.Capture(failure);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Creates an explicitly forward-only PCM cursor whose complete extent is discovered at actual EOF.</summary>
    /// <param name="stream">Readable PCM bytes beginning at the first sample; Length and Position are never queried.</param>
    /// <param name="sampleRate">Positive frames per second.</param>
    /// <param name="channels">One to 32 interleaved channels, retaining their original order.</param>
    /// <param name="encoding">The adapter's exact sample-container interpretation.</param>
    /// <param name="leaveOpen">Whether the caller retains stream disposal ownership.</param>
    /// <returns>A bounded source with unknown FrameCount and no seeking, even when the underlying stream can seek.</returns>
    /// <remarks>
    ///     Reads return available complete frames without waiting to fill the caller's buffer. A final partial
    ///     frame is an error. FrameCount becomes known only after a successful read observes aligned EOF; external
    ///     decoder/process success remains the enclosing adapter's responsibility.
    /// </remarks>
    public static PcmStreamAudioSource CreateStreaming(Stream stream, int sampleRate, int channels,
        PcmSampleEncoding encoding, bool leaveOpen = false)
    {
        return new PcmStreamAudioSource(stream, sampleRate, channels, encoding, null, leaveOpen);
    }

    /// <summary>Returns the first available whole frames while retaining only an incomplete interleaved frame.</summary>
    /// <param name="samples">A complete-frame destination already limited by the shared encoded-buffer bound.</param>
    /// <param name="token">Cancels every fragment read and sample conversion before publishing a new position.</param>
    /// <returns>The available sample count, or zero after aligned actual EOF publishes the final frame count.</returns>
    private async ValueTask<int> ReadStreamingAsync(Memory<float> samples, CancellationToken token)
    {
        if (FrameCount is not null)
        {
            return 0;
        }

        var byteLimit = samples.Length / Channels * _frameBytes;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var requested = byteLimit - _pendingBytes;
            var read = await _stream.ReadAsync(_encoded.AsMemory(_pendingBytes, requested), token)
                .ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (read < 0 || read > requested)
            {
                throw new InvalidDataException("PCM input returned an invalid byte count.");
            }

            if (read == 0)
            {
                if (_pendingBytes != 0)
                {
                    throw new EndOfStreamException("PCM input ended within an interleaved sample frame.");
                }

                Interlocked.Exchange(ref _frameCount, _streamedFrames);
                return 0;
            }

            var available = _pendingBytes + read;
            var frames = available / _frameBytes;
            if (frames == 0)
            {
                _pendingBytes = available;
                continue;
            }

            var end = checked(_streamedFrames + frames);
            var sampleCount = frames * Channels;
            Decode(samples.Span[..sampleCount], token);
            var completeBytes = frames * _frameBytes;
            var pendingBytes = available - completeBytes;
            if (pendingBytes > 0)
            {
                _encoded.AsSpan(completeBytes, pendingBytes).CopyTo(_encoded);
            }

            _pendingBytes = pendingBytes;
            Interlocked.Exchange(ref _streamedFrames, end);
            return sampleCount;
        }
    }

    /// <summary>Converts one bounded block, preserving signed extremes and per-channel sample order.</summary>
    /// <param name="samples">The complete-frame output span for the bytes just read.</param>
    /// <param name="token">Cancels after at most 1,024 sample conversions.</param>
    private void Decode(Span<float> samples, CancellationToken token)
    {
        for (var index = 0; index < samples.Length; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var bytes = _encoded.AsSpan(index * _sampleBytes, _sampleBytes);
            samples[index] = _encoding switch
            {
                PcmSampleEncoding.Unsigned8 => (bytes[0] - 128) / 128f,
                PcmSampleEncoding.Signed16LittleEndian => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768f,
                PcmSampleEncoding.Signed24LittleEndian => ReadSigned24(bytes) / 8388608f,
                PcmSampleEncoding.Signed32LittleEndian => (float)(BinaryPrimitives.ReadInt32LittleEndian(bytes) /
                                                                  2147483648d),
                PcmSampleEncoding.Float32LittleEndian => BinaryPrimitives.ReadSingleLittleEndian(bytes),
                PcmSampleEncoding.Float64LittleEndian => (float)BinaryPrimitives.ReadDoubleLittleEndian(bytes),
                _ => throw new InvalidOperationException("Unsupported PCM encoding.")
            };
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Sign-extends a three-byte little-endian signed sample without allocating a padded container.</summary>
    private static int ReadSigned24(ReadOnlySpan<byte> bytes)
    {
        return ((bytes[0] | (bytes[1] << 8) | (bytes[2] << 16)) << 8) >> 8;
    }
}
