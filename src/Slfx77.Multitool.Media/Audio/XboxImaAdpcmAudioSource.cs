// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Owns an independent seekable Xbox ADPCM cursor with one encoded block and one PCM block.</summary>
/// <remarks>
///     Construction borrows the stream until success. Reads, seeks and retryable disposal are serialized.
///     Malformed or canceled reads require a successful seek before further reads. Container inspection belongs to
///     WaveContainerReader or the application adapter; this source does not inspect or recapture a container.
/// </remarks>
public sealed class XboxImaAdpcmAudioSource : ISeekableAudioSource
{
    private readonly long _dataOrigin;
    private readonly byte[] _encoded;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly bool _leaveOpen;
    private readonly short[] _pcm;
    private readonly Stream _stream;
    private long _cachedBlock = -1;
    private long _framePosition;
    private bool _readFailed;
    private bool _retired;
    private bool _retiring;

    /// <summary>Accepts an application-identified Xbox ADPCM range within a readable seekable stream.</summary>
    /// <remarks>
    ///     The adapter supplies the codec identity, range, channel count and sample rate; no RIFF header is
    ///     inspected. Container metadata is synthesized with absolute stream offsets, the actual stream length,
    ///     average byte rate zero and no RIFF-size or format-extension declarations. The original position is not
    ///     changed during construction. The stream remains borrowed until construction succeeds, then the source
    ///     owns disposal unless leaveOpen is true.
    /// </remarks>
    /// <param name="stream">Independent cursor containing the complete caller-identified range.</param>
    /// <param name="dataOffset">Absolute byte offset of the first encoded block in the stream.</param>
    /// <param name="dataLength">Available encoded bytes, including any incomplete final block to ignore.</param>
    /// <param name="channels">One mono channel or two stereo channels.</param>
    /// <param name="sampleRate">Positive sample rate supplied by the adapter.</param>
    /// <param name="leaveOpen">Whether the caller retains stream disposal ownership after success.</param>
    /// <exception cref="ArgumentNullException">The stream is null.</exception>
    /// <exception cref="ArgumentException">The stream is not readable and seekable or reports a negative length.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The format arguments or absolute data range are invalid.</exception>
    /// <exception cref="InvalidDataException">The range contains no complete Xbox ADPCM block.</exception>
    /// <exception cref="OverflowException">The complete-block frame count exceeds Int64.</exception>
    public XboxImaAdpcmAudioSource(Stream stream, long dataOffset, long dataLength, int channels, int sampleRate,
        bool leaveOpen = false)
        : this(stream, CreateRangeContainer(stream, dataOffset, dataLength, channels, sampleRate), leaveOpen: leaveOpen)
    {
    }

    /// <summary>Accepts a readable seekable stream and verified Xbox WAVE metadata.</summary>
    /// <param name="stream">Independent cursor whose original RIFF begins at riffOrigin.</param>
    /// <param name="container">Verified source fields and actual data bounds, retained unchanged.</param>
    /// <param name="riffOrigin">Absolute origin corresponding to container-relative offsets.</param>
    /// <param name="leaveOpen">Whether the caller retains stream disposal ownership.</param>
    /// <exception cref="InvalidDataException">Recognized Xbox format geometry is malformed.</exception>
    public XboxImaAdpcmAudioSource(Stream stream, WaveContainerInfo container, long riffOrigin = 0,
        bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(container);
        if (!stream.CanRead || !stream.CanSeek)
        {
            throw new ArgumentException("Xbox ADPCM requires an independent readable seekable cursor.", nameof(stream));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(riffOrigin);
        if (container.DataOffset < 0 || container.DataLength < 0 || container.TotalLength < 0 ||
            container.DataOffset > container.TotalLength ||
            container.DataLength > container.TotalLength - container.DataOffset ||
            container.DeclaredDataLength < container.DataLength)
        {
            throw new InvalidDataException("The Xbox ADPCM data range exceeds its verified container extent.");
        }

        if (riffOrigin > long.MaxValue - container.TotalLength)
        {
            throw new ArgumentOutOfRangeException(nameof(riffOrigin), "The absolute Xbox WAVE extent overflows.");
        }

        if (container.FormatTag != XboxImaAdpcm.FormatTag || container.Channels is not (1 or 2) ||
            container.SampleRate <= 0 ||
            container.BlockAlign != XboxImaAdpcm.BlockAlignPerChannel * container.Channels ||
            container.BitsPerSample != 4 ||
            (container.SamplesPerBlock is { } declared && declared != XboxImaAdpcm.SamplesPerBlock))
        {
            throw new InvalidDataException("The Xbox ADPCM WAVE format has unsupported or invalid block geometry.");
        }

        var blocks = container.DataLength / container.BlockAlign;
        if (blocks <= 0)
        {
            throw new InvalidDataException("No complete Xbox ADPCM blocks are available.");
        }

        _dataOrigin = checked(riffOrigin + container.DataOffset);
        _encoded = new byte[container.BlockAlign];
        _pcm = new short[XboxImaAdpcm.SamplesPerBlock * container.Channels];
        Container = container;
        FrameCount = checked(blocks * XboxImaAdpcm.SamplesPerBlock);
        _stream = stream;
        _leaveOpen = leaveOpen;
    }

    /// <summary>Original inspected WAVE metadata, or synthesized adapter metadata with verified absolute stream bounds.</summary>
    public WaveContainerInfo Container { get; }

    /// <summary>Available bytes in complete decoded blocks; the rest are deliberately ignored.</summary>
    public long CompleteDataBytes => Container.DataLength - DroppedPartialBlockBytes;

    /// <summary>Available trailing bytes that cannot form a complete encoded block.</summary>
    public int DroppedPartialBlockBytes => (int)(Container.DataLength % Container.BlockAlign);

    /// <inheritdoc />
    /// <summary>Returns the positive samples-per-second rate from the admitted container or adapter metadata.</summary>
    public int SampleRate => Container.SampleRate;

    /// <inheritdoc />
    /// <summary>Returns the admitted mono or stereo channel count for interleaved PCM output.</summary>
    public int Channels => Container.Channels;

    /// <inheritdoc />
    public long? FrameCount { get; }

    /// <inheritdoc />
    /// <summary>Atomically reads the complete-frame position at which the next successful read will begin.</summary>
    public long FramePosition => Interlocked.Read(ref _framePosition);

    /// <inheritdoc />
    /// <summary>Reports indexed seeking because encoded block offsets are computed directly from the requested frame.</summary>
    public DecodedMediaSeekKind SeekKind => DecodedMediaSeekKind.Indexed;

    /// <summary>Returns at most the remaining frames of one decoded block, normalized by exactly 32768.</summary>
    /// <param name="samples">A positive whole-frame destination.</param>
    /// <param name="cancellationToken">Cancels gate admission, bounded input reads and sample publication.</param>
    /// <returns>The interleaved sample count, or zero at the complete-block endpoint.</returns>
    public async ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        if (samples.Length == 0 || samples.Length % Channels != 0)
        {
            throw new ArgumentException("Xbox ADPCM output requires a positive whole-frame buffer.", nameof(samples));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_retiring, this);
            if (_readFailed)
            {
                throw new InvalidOperationException("Seek the Xbox ADPCM cursor after a failed read.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (_framePosition == FrameCount!.Value)
            {
                return 0;
            }

            try
            {
                var block = _framePosition / XboxImaAdpcm.SamplesPerBlock;
                var firstFrame = (int)(_framePosition % XboxImaAdpcm.SamplesPerBlock);
                if (_cachedBlock != block)
                {
                    _stream.Position = checked(_dataOrigin + block * Container.BlockAlign);
                    await _stream.ReadExactlyAsync(_encoded, cancellationToken).ConfigureAwait(false);
                    XboxImaAdpcm.DecodeBlocks(_encoded, Channels, _pcm, block, cancellationToken);
                    _cachedBlock = block;
                }

                var frames = Math.Min(samples.Length / Channels, XboxImaAdpcm.SamplesPerBlock - firstFrame);
                for (var sample = 0; sample < frames * Channels; sample++)
                {
                    samples.Span[sample] = _pcm[firstFrame * Channels + sample] / 32768f;
                }

                cancellationToken.ThrowIfCancellationRequested();
                Interlocked.Add(ref _framePosition, frames);
                return frames * Channels;
            }
            catch
            {
                _readFailed = true;
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Repositions exactly, including within a block; the next read reloads that block independently.</summary>
    /// <param name="frameIndex">A frame from zero through the exclusive complete-block endpoint.</param>
    /// <param name="cancellationToken">Cancels before the accepted logical reposition.</param>
    /// <returns>The exact requested frame.</returns>
    public async ValueTask<long> SeekAsync(long frameIndex, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frameIndex, FrameCount!.Value);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_retiring, this);
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Exchange(ref _framePosition, frameIndex);
            _cachedBlock = -1;
            _readFailed = false;
            return frameIndex;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Closes admission, drains active work and releases the cursor; a failed release may be retried.</summary>
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _retiring = true;
            if (_retired)
            {
                return;
            }

            if (!_leaveOpen)
            {
                await _stream.DisposeAsync().ConfigureAwait(false);
            }

            _retired = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Admits an adapter's absolute range before the existing constructor takes stream ownership.</summary>
    private static WaveContainerInfo CreateRangeContainer(Stream stream, long dataOffset, long dataLength,
        int channels, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek)
        {
            throw new ArgumentException("Xbox ADPCM requires an independent readable seekable cursor.", nameof(stream));
        }

        if (channels is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "Xbox ADPCM requires one or two channels.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegative(dataOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(dataLength);
        if (dataOffset > long.MaxValue - dataLength)
        {
            throw new ArgumentOutOfRangeException(nameof(dataLength), "The absolute Xbox ADPCM range overflows.");
        }

        var totalLength = stream.Length;
        if (totalLength < 0)
        {
            throw new ArgumentException("The Xbox ADPCM cursor reports a negative length.", nameof(stream));
        }

        if (dataOffset > totalLength)
        {
            throw new ArgumentOutOfRangeException(nameof(dataOffset), "The Xbox ADPCM range starts beyond the stream.");
        }

        if (dataLength > totalLength - dataOffset)
        {
            throw new ArgumentOutOfRangeException(nameof(dataLength), "The Xbox ADPCM range exceeds the stream.");
        }

        return new WaveContainerInfo(XboxImaAdpcm.FormatTag, (ushort)channels, sampleRate, 0,
            (ushort)(XboxImaAdpcm.BlockAlignPerChannel * channels), 4, (dataOffset, dataLength, totalLength));
    }
}
