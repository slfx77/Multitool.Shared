// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Coalesces serializer flushes into bounded physical writes while borrowing the destination.</summary>
/// <remarks>
///     Nested JsonSerializer calls may flush their JSON writer after individual values. This stream keeps
///     those internal drains from becoming one destination write per vertex or scalar. Only Complete flushes the
///     final partial block; disposal after failure discards that block and never closes the borrowed destination.
/// </remarks>
internal sealed class ModelDumpBufferedStream : Stream
{
    private readonly byte[] _buffer = new byte[64 * 1024];
    private readonly CancellationToken _cancellationToken;
    private readonly Stream _destination;
    private int _count;
    private bool _disposed;

    /// <summary>Borrows a writable destination and the active write's cancellation lifetime.</summary>
    internal ModelDumpBufferedStream(Stream destination, CancellationToken cancellationToken)
    {
        _destination = destination;
        _cancellationToken = cancellationToken;
    }

    /// <summary>This adapter accepts writes only.</summary>
    public override bool CanRead => false;

    /// <summary>This adapter never changes destination position.</summary>
    public override bool CanSeek => false;

    /// <summary>Writes remain available until the private adapter is disposed.</summary>
    public override bool CanWrite => !_disposed;

    /// <summary>Length is unavailable on this forward-only adapter.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Position is unavailable on this forward-only adapter.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Accepts internal serializer drains without forcing one physical write per scalar.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Copies one requested array segment into the bounded output path.</summary>
    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    /// <summary>Writes complete fixed-size blocks and retains at most one incomplete block.</summary>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        while (!buffer.IsEmpty)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var copied = Math.Min(_buffer.Length - _count, buffer.Length);
            buffer[..copied].CopyTo(_buffer.AsSpan(_count));
            _count += copied;
            buffer = buffer[copied..];
            if (_count == _buffer.Length)
            {
                _destination.Write(_buffer);
                _count = 0;
            }
        }
    }

    /// <summary>Publishes the final partial block and flushes once, with no cancellation check after completion.</summary>
    internal void Complete()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _cancellationToken.ThrowIfCancellationRequested();
        if (_count != 0)
        {
            _destination.Write(_buffer.AsSpan(0, _count));
            _count = 0;
        }

        _destination.Flush();
    }

    /// <summary>Rejects reading without touching the borrowed destination.</summary>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects seeking without touching the borrowed destination.</summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects truncation without touching the borrowed destination.</summary>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Discards pending bytes without flushing or disposing the borrowed destination.</summary>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        _count = 0;
        base.Dispose(disposing);
    }
}
