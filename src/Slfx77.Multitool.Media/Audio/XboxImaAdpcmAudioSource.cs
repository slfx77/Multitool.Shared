// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Owns an independent seekable Xbox ADPCM cursor with one encoded block and one PCM block.</summary>
/// <remarks>Construction borrows the stream until success. Reads, seeks and retryable disposal are serialized.
/// Malformed or canceled reads require a successful seek before further reads. Container inspection belongs to
/// WaveContainerReader; this source accepts its already verified source-relative bounds without recapturing input.</remarks>
public sealed class XboxImaAdpcmAudioSource : ISeekableAudioSource
{
    private readonly Stream _stream;
    private readonly long _dataOrigin;
    private readonly byte[] _encoded;
    private readonly short[] _pcm;
    private readonly bool _leaveOpen;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _cachedBlock = -1;
    private long _framePosition;
    private bool _readFailed;
    private bool _retiring;
    private bool _retired;

    /// <summary>Accepts a readable seekable stream and verified Xbox WAVE metadata.</summary>
    /// <param name="stream">Independent cursor whose original RIFF begins at riffOrigin.</param>
    /// <param name="container">Verified source fields and actual data bounds, retained unchanged.</param>
    /// <param name="riffOrigin">Absolute origin corresponding to container-relative offsets.</param>
    /// <param name="leaveOpen">Whether the caller retains stream disposal ownership.</param>
    /// <exception cref="InvalidDataException">Recognized Xbox format geometry is malformed.</exception>
    public XboxImaAdpcmAudioSource(Stream stream, WaveContainerInfo container, long riffOrigin = 0, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(container);
        if (!stream.CanRead || !stream.CanSeek)
            throw new ArgumentException("Xbox ADPCM requires an independent readable seekable cursor.", nameof(stream));
        ArgumentOutOfRangeException.ThrowIfNegative(riffOrigin);
        if (container.DataOffset < 0 || container.DataLength < 0 || container.TotalLength < 0 ||
            container.DataOffset > container.TotalLength || container.DataLength > container.TotalLength - container.DataOffset ||
            container.DeclaredDataLength < container.DataLength)
            throw new InvalidDataException("The Xbox ADPCM data range exceeds its verified container extent.");
        if (riffOrigin > long.MaxValue - container.TotalLength)
            throw new ArgumentOutOfRangeException(nameof(riffOrigin), "The absolute Xbox WAVE extent overflows.");
        if (container.FormatTag != XboxImaAdpcm.FormatTag || container.Channels is not (1 or 2) ||
            container.SampleRate <= 0 || container.BlockAlign != XboxImaAdpcm.BlockAlignPerChannel * container.Channels ||
            container.BitsPerSample != 4 || container.SamplesPerBlock is { } declared && declared != XboxImaAdpcm.SamplesPerBlock)
            throw new InvalidDataException("The Xbox ADPCM WAVE format has unsupported or invalid block geometry.");
        var blocks = container.DataLength / container.BlockAlign;
        if (blocks <= 0) throw new InvalidDataException("No complete Xbox ADPCM blocks are available.");
        _dataOrigin = checked(riffOrigin + container.DataOffset);
        _encoded = new byte[container.BlockAlign];
        _pcm = new short[XboxImaAdpcm.SamplesPerBlock * container.Channels];
        Container = container;
        FrameCount = checked(blocks * XboxImaAdpcm.SamplesPerBlock);
        _stream = stream;
        _leaveOpen = leaveOpen;
    }

    /// <summary>The original format fields, declared extents and verified available data extent.</summary>
    public WaveContainerInfo Container { get; }
    /// <summary>Available bytes in complete decoded blocks; the rest are deliberately ignored.</summary>
    public long CompleteDataBytes => Container.DataLength - DroppedPartialBlockBytes;
    /// <summary>Available trailing bytes that cannot form a complete encoded block.</summary>
    public int DroppedPartialBlockBytes => (int)(Container.DataLength % Container.BlockAlign);
    /// <inheritdoc />
    public int SampleRate => Container.SampleRate;
    /// <inheritdoc />
    public int Channels => Container.Channels;
    /// <inheritdoc />
    public long? FrameCount { get; }
    /// <inheritdoc />
    public long FramePosition => Interlocked.Read(ref _framePosition);
    /// <inheritdoc />
    public DecodedMediaSeekKind SeekKind => DecodedMediaSeekKind.Indexed;

    /// <summary>Returns at most the remaining frames of one decoded block, normalized by exactly 32768.</summary>
    /// <param name="samples">A positive whole-frame destination.</param>
    /// <param name="cancellationToken">Cancels gate admission, bounded input reads and sample publication.</param>
    /// <returns>The interleaved sample count, or zero at the complete-block endpoint.</returns>
    public async ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        if (samples.Length == 0 || samples.Length % Channels != 0)
            throw new ArgumentException("Xbox ADPCM output requires a positive whole-frame buffer.", nameof(samples));
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_retiring, this);
            if (_readFailed) throw new InvalidOperationException("Seek the Xbox ADPCM cursor after a failed read.");
            cancellationToken.ThrowIfCancellationRequested();
            if (_framePosition == FrameCount!.Value) return 0;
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
                    samples.Span[sample] = _pcm[firstFrame * Channels + sample] / 32768f;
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
        finally { _gate.Release(); }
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
        finally { _gate.Release(); }
    }

    /// <summary>Closes admission, drains active work and releases the cursor; a failed release may be retried.</summary>
    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _retiring = true;
            if (_retired) return;
            if (!_leaveOpen) await _stream.DisposeAsync().ConfigureAwait(false);
            _retired = true;
        }
        finally { _gate.Release(); }
    }
}
