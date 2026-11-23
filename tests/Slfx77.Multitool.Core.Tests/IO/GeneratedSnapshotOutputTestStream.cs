// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>
///     Injects actual partial-write or flush failures into the borrowed-output seam without replacing snapshot
///     admission logic.
/// </summary>
internal sealed class GeneratedSnapshotOutputTestStream : Stream
{
    private readonly IOException? _flushFailure;
    private readonly IOException? _writeFailure;
    private readonly int _writePrefixSize;
    private bool _disposed;
    private long _written;

    /// <summary>Defines a partial-write failure or a flush failure for a tiny owned test stream.</summary>
    /// <param name="writeFailure">The original exception thrown after accepting the configured write prefix.</param>
    /// <param name="flushFailure">The original exception thrown while flushing.</param>
    /// <param name="writePrefixSize">The number of bytes accepted before an injected write failure.</param>
    internal GeneratedSnapshotOutputTestStream(IOException? writeFailure = null, IOException? flushFailure = null,
        int writePrefixSize = 0)
    {
        _writeFailure = writeFailure;
        _flushFailure = flushFailure;
        _writePrefixSize = writePrefixSize;
    }

    /// <summary>False because the test seam never reads stored data.</summary>
    public override bool CanRead => false;

    /// <summary>False because the test seam only accepts sequential output.</summary>
    public override bool CanSeek => false;

    /// <summary>Whether the test owner remains writable after its borrowed wrapper retires.</summary>
    public override bool CanWrite => !_disposed;

    /// <summary>Gets the actual bytes accepted before any injected failure.</summary>
    public override long Length => _written;

    /// <summary>Gets the accepted extent and rejects changing the output cursor.</summary>
    public override long Position
    {
        get => _written;
        set => throw new NotSupportedException();
    }

    /// <summary>Rejects reading because this seam only exercises writes.</summary>
    /// <param name="buffer">The unsupported destination.</param>
    /// <param name="offset">The unsupported destination offset.</param>
    /// <param name="count">The unsupported read count.</param>
    /// <returns>No result because reading is unsupported.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects moving the output cursor.</summary>
    /// <param name="offset">The unsupported displacement.</param>
    /// <param name="origin">The unsupported seek origin.</param>
    /// <returns>No result because seeking is unsupported.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects independent output resizing.</summary>
    /// <param name="value">The unsupported requested extent.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Delegates a validated array segment to the partial-write seam.</summary>
    /// <param name="buffer">The borrowed source array.</param>
    /// <param name="offset">The first source byte.</param>
    /// <param name="count">The number of requested bytes.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    /// <summary>Accepts a bounded prefix before throwing the exact configured write exception, or accepts the full write.</summary>
    /// <param name="buffer">The borrowed source bytes; no payload is retained.</param>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_writeFailure != null)
        {
            _written += Math.Min(buffer.Length, _writePrefixSize);
            throw _writeFailure;
        }

        _written += buffer.Length;
    }

    /// <summary>Throws the exact configured flush failure without altering the accepted byte count.</summary>
    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_flushFailure != null)
        {
            throw _flushFailure;
        }
    }

    /// <summary>Retires this test-owned stream independently of any borrowed output wrapper.</summary>
    /// <param name="disposing">Whether managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }
}
