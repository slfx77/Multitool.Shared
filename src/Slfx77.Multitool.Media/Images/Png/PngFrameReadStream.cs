// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Presents one static PNG over borrowed compressed ranges without staging their payloads.</summary>
/// <remarks>
/// The owner serializes the immutable source through disposal. Only the small PNG prefix, twelve bytes per
/// source chunk, range indexes and one 64-KiB CRC scratch buffer are retained. Reads restore the original
/// cursor through the existing borrowed-range adapter. No source, decoded pixels or native handle is owned.
/// </remarks>
internal sealed class PngFrameReadStream : Stream
{
    private static readonly byte[] EndChunk = [0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130];
    private readonly BorrowedReadOnlyRangeStream _source;
    private readonly byte[] _prefix;
    private readonly (long Offset, int Length)[] _ranges;
    private readonly byte[][] _envelopes;
    private readonly long[] _starts;
    private readonly long _dataEnd;
    private readonly CancellationToken _token;
    private long _position;
    private bool _disposed;

    /// <summary>Prepares checked IDAT envelopes using bounded scratch, borrowing every compressed source range.</summary>
    /// <param name="source">The stable source, retained and serialized by the caller.</param>
    /// <param name="prefix">Owned signature, frame IHDR and required palette/transparency chunks.</param>
    /// <param name="ranges">Validated compressed ranges, excluding each fdAT sequence word.</param>
    /// <param name="token">Cancels CRC preparation and reads; cleanup may still restore the virtual cursor.</param>
    internal PngFrameReadStream(Stream source, byte[] prefix, IReadOnlyList<(long Offset, int Length)> ranges,
        CancellationToken token)
    {
        _source = new BorrowedReadOnlyRangeStream(source, 0, source.Length, token);
        _prefix = prefix;
        _ranges = ranges.ToArray();
        _envelopes = new byte[_ranges.Length][];
        _starts = new long[_ranges.Length];
        _token = token;
        try
        {
            var scratch = new byte[65536];
            var end = (long)prefix.Length;
            for (var index = 0; index < _ranges.Length; index++)
            {
                token.ThrowIfCancellationRequested();
                var range = _ranges[index];
                if (range.Offset < 0 || range.Length < 0 || range.Offset > source.Length - range.Length)
                {
                    throw new InvalidDataException("PNG compressed range exceeds its retained source.");
                }
                _starts[index] = end;
                end = checked(end + range.Length + 12L);
                var envelope = new byte[12];
                BinaryPrimitives.WriteInt32BigEndian(envelope, range.Length);
                "IDAT"u8.CopyTo(envelope.AsSpan(4));
                var crc = PngAnimationDecoder.UpdateCrc(uint.MaxValue, envelope.AsSpan(4, 4));
                _source.Position = range.Offset;
                for (var left = range.Length; left > 0;)
                {
                    token.ThrowIfCancellationRequested();
                    var count = Math.Min(left, scratch.Length);
                    _source.ReadExactly(scratch.AsSpan(0, count));
                    crc = PngAnimationDecoder.UpdateCrc(crc, scratch.AsSpan(0, count));
                    left -= count;
                }
                BinaryPrimitives.WriteUInt32BigEndian(envelope.AsSpan(8), ~crc);
                _envelopes[index] = envelope;
            }
            _dataEnd = end;
            _ = checked(end + EndChunk.Length);
            token.ThrowIfCancellationRequested();
        }
        catch
        {
            _source.Dispose();
            throw;
        }
    }

    /// <summary>Whether this private borrowed view still admits reads.</summary>
    public override bool CanRead => !_disposed;
    /// <summary>Whether its independent virtual cursor remains available.</summary>
    public override bool CanSeek => !_disposed;
    /// <summary>Source mutation is never exposed.</summary>
    public override bool CanWrite => false;
    /// <summary>The checked virtual PNG extent, independent of the compressed payload's allocation size.</summary>
    public override long Length { get { Check(); return _dataEnd + EndChunk.Length; } }
    /// <summary>The independent virtual position, never before the PNG or after its IEND.</summary>
    public override long Position
    {
        get { Check(); return _position; }
        set
        {
            Check();
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, Length);
            _position = value;
        }
    }

    /// <summary>Copies small synthetic envelopes or reads directly from a bounded borrowed compressed range.</summary>
    /// <param name="buffer">The caller-owned destination.</param>
    /// <returns>A fragment of at most 64 KiB, or zero at the virtual end.</returns>
    public override int Read(Span<byte> buffer)
    {
        Check();
        _token.ThrowIfCancellationRequested();
        if (buffer.IsEmpty || _position == Length)
        {
            return 0;
        }
        buffer = buffer[..Math.Min(buffer.Length, 65536)];
        int count;
        if (_position < _prefix.Length)
        {
            count = Math.Min(buffer.Length, _prefix.Length - (int)_position);
            _prefix.AsSpan((int)_position, count).CopyTo(buffer);
        }
        else if (_position >= _dataEnd)
        {
            count = Math.Min(buffer.Length, EndChunk.Length - (int)(_position - _dataEnd));
            EndChunk.AsSpan((int)(_position - _dataEnd), count).CopyTo(buffer);
        }
        else
        {
            var index = Array.BinarySearch(_starts, _position);
            if (index < 0)
            {
                index = ~index - 1;
            }
            var within = _position - _starts[index];
            var range = _ranges[index];
            if (within < 8)
            {
                count = Math.Min(buffer.Length, 8 - (int)within);
                _envelopes[index].AsSpan((int)within, count).CopyTo(buffer);
            }
            else if (within >= range.Length + 8L)
            {
                var crcOffset = (int)(within - range.Length - 8);
                count = Math.Min(buffer.Length, 4 - crcOffset);
                _envelopes[index].AsSpan(8 + crcOffset, count).CopyTo(buffer);
            }
            else
            {
                count = (int)Math.Min(buffer.Length, range.Length + 8L - within);
                _source.Position = checked(range.Offset + within - 8);
                count = _source.Read(buffer[..count]);
            }
        }
        _position += count;
        _token.ThrowIfCancellationRequested();
        return count;
    }

    /// <summary>Preserves array validation while using the same bounded borrowed read.</summary>
    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    /// <summary>Seeks only inside the virtual static PNG, without touching the source cursor.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = checked(offset + (origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => Position,
            SeekOrigin.End => Length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        }));
        return Position;
    }

    /// <summary>Checks retirement without preventing cursor restoration after cancellation.</summary>
    private void Check()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Releases only the private borrowed view; the original source remains caller-owned.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _source.Dispose();
        }
        _disposed = true;
        base.Dispose(disposing);
    }

    /// <summary>The read-only view has no buffered output.</summary>
    public override void Flush() => Check();
    /// <summary>Rejects resizing of borrowed encoded bytes.</summary>
    public override void SetLength(long value) => throw new NotSupportedException("PNG frame input is read-only.");
    /// <summary>Rejects writes to borrowed encoded bytes.</summary>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("PNG frame input is read-only.");
}
