using System.Buffers.Binary;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Reads already-validated consecutive IDAT payloads without concatenating another encoded buffer.</summary>
/// <remarks>
///     This private validation stream throws on unexpected physical exhaustion. The public zlib reader
///     must observe its own completed datastream before requesting more input. It is used synchronously and
///     sequentially; it neither owns the borrowed PNG memory nor exposes a decoder or a global compression policy.
/// </remarks>
internal sealed class ScenePngIdatStream : Stream
{
    private readonly int _afterLastChunk;
    private readonly CancellationToken _cancellationToken;
    private readonly ReadOnlyMemory<byte> _encoded;
    private bool _disposed;
    private int _nextChunk;
    private int _payloadOffset;
    private int _remaining;

    /// <summary>Borrows the exact checked IDAT run until synchronous validation finishes.</summary>
    /// <param name="encoded">Owned-by-caller complete PNG bytes.</param>
    /// <param name="firstChunk">Offset of the first checked IDAT length field.</param>
    /// <param name="afterLastChunk">Exclusive end of the last consecutive IDAT including its CRC.</param>
    /// <param name="cancellationToken">Cancellation observed for reads and chunk boundaries.</param>
    internal ScenePngIdatStream(ReadOnlyMemory<byte> encoded, int firstChunk, int afterLastChunk,
        CancellationToken cancellationToken)
    {
        if (firstChunk < 8 || afterLastChunk <= firstChunk || afterLastChunk > encoded.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(firstChunk));
        }

        _encoded = encoded;
        _nextChunk = firstChunk;
        _afterLastChunk = afterLastChunk;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Gets whether this borrowed input is still available.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Gets false because validating inflater input is forward-only.</summary>
    public override bool CanSeek => false;

    /// <summary>Gets false because encoded source bytes remain immutable.</summary>
    public override bool CanWrite => false;

    /// <summary>Rejects whole-stream length queries; only the private checked chunk run is readable.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Rejects seeking or an inferred compressed-consumption position.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Copies bounded chunk payloads; a positive-size request past physical input is an invalid zlib truncation.</summary>
    /// <param name="buffer">Destination for encoded bytes; empty requests return zero.</param>
    /// <returns>Positive bytes copied, or zero only for an empty request.</returns>
    /// <exception cref="InvalidDataException">The validated run is exhausted or inconsistent.</exception>
    /// <exception cref="ObjectDisposedException">The borrowing scope ended.</exception>
    /// <exception cref="OperationCanceledException">Validation was canceled.</exception>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (buffer.IsEmpty)
        {
            return 0;
        }

        _cancellationToken.ThrowIfCancellationRequested();
        var written = 0;
        while (written < buffer.Length)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (_remaining == 0)
            {
                if (_nextChunk == _afterLastChunk)
                {
                    if (written != 0)
                    {
                        return written;
                    }

                    throw new InvalidDataException("The PNG zlib stream requested missing compressed input.");
                }

                if (_afterLastChunk - _nextChunk < 12)
                {
                    throw new InvalidDataException("The PNG IDAT run has a truncated chunk.");
                }

                var chunk = _encoded.Span[_nextChunk..];
                var length = BinaryPrimitives.ReadUInt32BigEndian(chunk);
                if (length > (uint)(_afterLastChunk - _nextChunk - 12) ||
                    BinaryPrimitives.ReadUInt32BigEndian(chunk[4..]) != 0x49444154)
                {
                    throw new InvalidDataException("The PNG IDAT run changed after admission.");
                }

                _remaining = checked((int)length);
                _payloadOffset = _nextChunk + 8;
                _nextChunk = checked(_payloadOffset + _remaining + 4);
                if (_remaining == 0)
                {
                    continue;
                }
            }

            var count = Math.Min(buffer.Length - written, _remaining);
            _encoded.Span.Slice(_payloadOffset, count).CopyTo(buffer[written..]);
            _payloadOffset += count;
            _remaining -= count;
            written += count;
        }

        return written;
    }

    /// <summary>Routes the public array overload through the same checked synchronous read path.</summary>
    /// <param name="buffer">Destination array.</param>
    /// <param name="offset">First destination byte.</param>
    /// <param name="count">Maximum bytes to copy.</param>
    /// <returns>The checked payload byte count.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Performs no write operation on this read-only input.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Rejects changing source position.</summary>
    /// <param name="offset">Unsupported offset.</param>
    /// <param name="origin">Unsupported origin.</param>
    /// <returns>No value; seeking is unsupported.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects changing the borrowed source length.</summary>
    /// <param name="value">Unsupported new length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects modification of encoded PNG bytes.</summary>
    /// <param name="buffer">Unsupported write source.</param>
    /// <param name="offset">Unsupported source offset.</param>
    /// <param name="count">Unsupported byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Ends the borrowing scope without disposing or mutating the caller's PNG buffer.</summary>
    /// <param name="disposing">Whether deterministic managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }
}
