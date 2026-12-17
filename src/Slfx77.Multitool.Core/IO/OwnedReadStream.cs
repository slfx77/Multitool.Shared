// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.IO;

/// <summary>Transfers a read cursor together with the prerequisite that must outlive its reads.</summary>
/// <remarks>
///     No payload is copied and no new source or lease is created. Ownership transfers after construction
///     succeeds. The caller serializes cursor operations and completes reads before disposal. Retirement
///     closes the cursor first, then its prerequisite; a failure retains the unfinished owner for an explicit
///     retry on this same stream. Both synchronous and asynchronous retirement reject further reads immediately.
/// </remarks>
public sealed class OwnedReadStream : Stream
{
    private readonly Stream _cursor;
    private readonly IDisposable _owner;
    private bool _cursorRetired;
    private bool _disposed;
    private bool _ownerRetired;

    /// <summary>Accepts a readable cursor and its existing disposal prerequisite without reading or seeking.</summary>
    /// <param name="cursor">The cursor transferred to this stream.</param>
    /// <param name="owner">The prerequisite transferred to this stream and released after the cursor.</param>
    /// <exception cref="ArgumentNullException">An input is null.</exception>
    /// <exception cref="ArgumentException">The cursor is not readable.</exception>
    public OwnedReadStream(Stream cursor, IDisposable owner)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        ArgumentNullException.ThrowIfNull(owner);
        if (!cursor.CanRead)
        {
            throw new ArgumentException("An owned read cursor must be readable.", nameof(cursor));
        }

        _cursor = cursor;
        _owner = owner;
    }

    /// <summary>Whether this stream remains readable.</summary>
    public override bool CanRead => !_disposed && _cursor.CanRead;

    /// <summary>Whether this stream still exposes its cursor's existing seek capability.</summary>
    public override bool CanSeek => !_disposed && _cursor.CanSeek;

    /// <summary>False because ownership transfer does not grant write access.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the cursor's original length, retaining its unsupported-length behavior.</summary>
    public override long Length
    {
        get
        {
            ThrowIfDisposed();
            return _cursor.Length;
        }
    }

    /// <summary>Gets or sets the original cursor position, retaining its seek bounds and conventions.</summary>
    public override long Position
    {
        get
        {
            ThrowIfDisposed();
            return _cursor.Position;
        }
        set
        {
            ThrowIfDisposed();
            _cursor.Position = value;
        }
    }

    /// <summary>Reads a validated caller-owned array segment.</summary>
    /// <param name="buffer">The destination array.</param>
    /// <param name="offset">The first destination index.</param>
    /// <param name="count">The maximum byte count.</param>
    /// <returns>The cursor's actual read count.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        ThrowIfDisposed();
        return _cursor.Read(buffer, offset, count);
    }

    /// <summary>Reads directly into the caller's destination without staging a payload.</summary>
    /// <param name="buffer">The bounded destination.</param>
    /// <returns>The cursor's actual read count.</returns>
    public override int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();
        return _cursor.Read(buffer);
    }

    /// <summary>Reads one byte using the original cursor.</summary>
    /// <returns>The byte value, or minus one at the cursor's end.</returns>
    public override int ReadByte()
    {
        ThrowIfDisposed();
        return _cursor.ReadByte();
    }

    /// <summary>Forwards an asynchronous array read with the caller's unchanged cancellation token.</summary>
    /// <param name="buffer">The destination retained through completion.</param>
    /// <param name="offset">Its first index.</param>
    /// <param name="count">The maximum byte count.</param>
    /// <param name="cancellationToken">Cancels this read.</param>
    /// <returns>The cursor's read task; finish it before seeking or retiring this stream.</returns>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        ThrowIfDisposed();
        return _cursor.ReadAsync(buffer, offset, count, cancellationToken);
    }

    /// <summary>Forwards an asynchronous memory read without adding another buffer.</summary>
    /// <param name="buffer">The destination retained through completion.</param>
    /// <param name="cancellationToken">Cancels this read.</param>
    /// <returns>The cursor's read completion; finish it before seeking or retiring this stream.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        return _cursor.ReadAsync(buffer, cancellationToken);
    }

    /// <summary>Uses the cursor's existing seek rules without translating its result.</summary>
    /// <param name="offset">The displacement.</param>
    /// <param name="origin">The displacement's origin.</param>
    /// <returns>The cursor's resulting position.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfDisposed();
        return _cursor.Seek(offset, origin);
    }

    /// <summary>Delegates the original read cursor's flush behavior.</summary>
    public override void Flush()
    {
        ThrowIfDisposed();
        _cursor.Flush();
    }

    /// <summary>Rejects mutation of the retained input extent.</summary>
    /// <param name="value">The rejected proposed length.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("The owned cursor is read-only.");
    }

    /// <summary>Rejects writing to the retained input.</summary>
    /// <param name="buffer">The rejected bytes.</param>
    /// <param name="offset">The unused starting index.</param>
    /// <param name="count">The unused byte count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("The owned cursor is read-only.");
    }

    /// <summary>Closes the cursor before its prerequisite, retaining failed steps for a later disposal retry.</summary>
    /// <param name="disposing">Whether explicit managed retirement is requested.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _disposed = true;
            if (!_cursorRetired)
            {
                _cursor.Dispose();
                _cursorRetired = true;
            }

            RetireOwner();
        }

        base.Dispose(disposing);
    }

    /// <summary>Awaits cursor retirement before releasing its prerequisite and permits retry after either step fails.</summary>
    /// <returns>Completion of ordered retirement; successfully completed steps are never repeated.</returns>
    public override async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (!_cursorRetired)
        {
            await _cursor.DisposeAsync().ConfigureAwait(false);
            _cursorRetired = true;
        }

        RetireOwner();
        await base.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Releases the prerequisite once after the cursor has successfully retired.</summary>
    private void RetireOwner()
    {
        if (_ownerRetired)
        {
            return;
        }

        if (!ReferenceEquals(_cursor, _owner))
        {
            _owner.Dispose();
        }

        _ownerRetired = true;
    }

    /// <summary>Rejects operations as soon as disposal begins, including while a failed retirement awaits retry.</summary>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
