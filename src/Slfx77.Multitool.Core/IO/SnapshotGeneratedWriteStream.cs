// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Provides bounded, hashed forward writes while borrowing the snapshot factory's private file and hash.</summary>
/// <remarks>Operations must not overlap. Disposal closes local admission only and never disposes either borrowed owner.</remarks>
internal sealed class SnapshotGeneratedWriteStream : Stream
{
    private readonly CancellationToken _cancellationToken;
    private readonly IncrementalHash _hash;
    private readonly long _maximumBytes;
    private readonly Stream _output;
    private bool _disposed;
    private ExceptionDispatchInfo? _failure;
    private long _length;

    /// <summary>Borrows the factory's empty private output and digest without transferring either owner.</summary>
    /// <param name="output">The factory-owned writable private stream.</param>
    /// <param name="hash">The factory-owned incremental digest of successfully completed writes.</param>
    /// <param name="maximumBytes">The nonnegative maximum logical output extent.</param>
    /// <param name="cancellationToken">The preparation token checked at all writing boundaries.</param>
    internal SnapshotGeneratedWriteStream(Stream output, IncrementalHash hash, long maximumBytes,
        CancellationToken cancellationToken)
    {
        _output = output;
        _hash = hash;
        _maximumBytes = maximumBytes;
        _cancellationToken = cancellationToken;
    }

    /// <summary>False because generated output cannot be inspected through the producer's cursor.</summary>
    public override bool CanRead => false;

    /// <summary>False because the producer cannot alter output already included in its digest.</summary>
    public override bool CanSeek => false;

    /// <summary>Whether this local admission remains open for sequential writes.</summary>
    public override bool CanWrite => !_disposed;

    /// <summary>Gets the completed write count, retained as metadata after local admission closes.</summary>
    public override long Length => _length;

    /// <summary>Gets the completed write count; changing the forward cursor is unsupported.</summary>
    public override long Position
    {
        get => _length;
        set => throw new NotSupportedException("Generated snapshot output cannot seek.");
    }

    /// <summary>Rejects reading the factory's private output through its borrowed write cursor.</summary>
    /// <param name="buffer">The unsupported destination.</param>
    /// <param name="offset">The unsupported destination offset.</param>
    /// <param name="count">The unsupported read count.</param>
    /// <returns>No result because this cursor is forward-write-only.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("Generated snapshot output is write-only.");
    }

    /// <summary>Rejects moving the cursor outside sequentially appended output.</summary>
    /// <param name="offset">The unsupported seek displacement.</param>
    /// <param name="origin">The unsupported seek origin.</param>
    /// <returns>No result because seeking is unsupported.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException("Generated snapshot output cannot seek.");
    }

    /// <summary>Rejects resizing bytes independently of bounded, hashed writes.</summary>
    /// <param name="value">The unsupported requested extent.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException("Generated snapshot output cannot resize.");
    }

    /// <summary>Validates the source segment before applying the bounded sequential-write policy.</summary>
    /// <param name="buffer">The borrowed source bytes.</param>
    /// <param name="offset">The first source byte.</param>
    /// <param name="count">The number of bytes to append.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    /// <summary>Appends and hashes one bounded write without retaining or copying its source bytes.</summary>
    /// <param name="buffer">The bytes borrowed until this synchronous operation finishes.</param>
    /// <exception cref="ObjectDisposedException">The producer's local admission has closed.</exception>
    /// <exception cref="NotSupportedException">This write would exceed the maximum output extent.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before or after the underlying write.</exception>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ThrowIfUnavailable();
        if (buffer.Length > _maximumBytes - _length)
        {
            throw new NotSupportedException("The generated snapshot exceeds the allowed byte count.");
        }

        try
        {
            _output.Write(buffer);
            _cancellationToken.ThrowIfCancellationRequested();
            _hash.AppendData(buffer);
            _length += buffer.Length;
        }
        catch (Exception failure)
        {
            RetainOutputFailure(failure);
            throw;
        }
    }

    /// <summary>Appends a single byte through the same admission, limit, cancellation, and digest checks.</summary>
    /// <param name="value">The byte to append.</param>
    public override void WriteByte(byte value)
    {
        Span<byte> buffer = stackalloc byte[1];
        buffer[0] = value;
        Write(buffer);
    }

    /// <summary>Completes the array write synchronously without scheduling work that can outlive the producer.</summary>
    /// <param name="buffer">The borrowed source array.</param>
    /// <param name="offset">The first source byte.</param>
    /// <param name="count">The number of bytes to append.</param>
    /// <param name="cancellationToken">An additional token checked before and after writing.</param>
    /// <returns>A completed task after writing finishes.</returns>
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Write(buffer, offset, count);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <summary>Completes the memory write synchronously without retaining bytes or creating pending producer work.</summary>
    /// <param name="buffer">The bytes borrowed until this method returns.</param>
    /// <param name="cancellationToken">An additional token checked before and after writing.</param>
    /// <returns>A completed result after writing finishes.</returns>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Write(buffer.Span);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }

    /// <summary>Flushes borrowed output while this local admission and preparation token remain valid.</summary>
    public override void Flush()
    {
        ThrowIfUnavailable();
        try
        {
            _output.Flush();
            _cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception failure)
        {
            RetainOutputFailure(failure);
            throw;
        }
    }

    /// <summary>Flushes synchronously without introducing an independent pending lifetime.</summary>
    /// <param name="cancellationToken">An additional token checked before and after flushing.</param>
    /// <returns>A completed task after the flush finishes.</returns>
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Flush();
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <summary>Closes only producer admission, leaving the factory's output and hash owners untouched.</summary>
    /// <param name="disposing">Whether the caller requested managed disposal.</param>
    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }

    /// <summary>Rejects publication after an output failure, including when the producer caught that failure and returned.</summary>
    /// <remarks>
    ///     Partial writes cannot leave a file extent or digest eligible for admission. The first output failure retains
    ///     its identity and stack.
    /// </remarks>
    internal void ThrowIfFailed()
    {
        _failure?.Throw();
    }

    /// <summary>Captures the first output failure and closes producer admission without disposing either borrowed owner.</summary>
    /// <param name="failure">The underlying write, hash, flush, or post-I/O cancellation failure.</param>
    private void RetainOutputFailure(Exception failure)
    {
        _failure ??= ExceptionDispatchInfo.Capture(failure);
        _disposed = true;
    }

    /// <summary>Rejects sticky output failures and retired admission before checking cancellation for an open producer.</summary>
    /// <exception cref="ObjectDisposedException">Local write admission has ended.</exception>
    /// <exception cref="OperationCanceledException">The preparation token is canceled.</exception>
    private void ThrowIfUnavailable()
    {
        ThrowIfFailed();
        ObjectDisposedException.ThrowIf(_disposed, this);
        _cancellationToken.ThrowIfCancellationRequested();
    }
}
