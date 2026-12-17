// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;

namespace Slfx77.Multitool.Media.IO;

/// <summary>Hashes raw text bytes while a standard reader performs encoding detection and decoding.</summary>
/// <remarks>
///     The source is borrowed. Disposal releases only the hash and never publishes a transcript entry.
///     Reads are serialized, bounded to 64 KiB and coalesced across short fragments so BOM detection sees the
///     same initial bytes as the previous in-memory input. No payload-sized storage or source seeks are required.
/// </remarks>
/// <param name="source">Readable borrowed input, serialized by the caller.</param>
/// <param name="fingerprint">Optional borrowed cancellation owner; publication occurs outside this wrapper.</param>
/// <param name="length">Optional captured remaining extent; null means consume through actual EOF.</param>
/// <param name="maximumBytes">Optional encoded byte budget; an unknown extent requires an EOF probe at this limit.</param>
/// <param name="cancellationToken">Optional operation cancellation in addition to the transcript lifetime.</param>
internal sealed class SourceTextReadStream(
    Stream source,
    SourceReadFingerprint? fingerprint,
    long? length,
    int? maximumBytes = null,
    CancellationToken cancellationToken = default) : Stream
{
    private const int MaximumReadBytes = 64 * 1024;
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private bool _atEnd;
    private bool _completed;
    private bool _disposed;

    /// <summary>Gets the complete raw byte count, including BOM and malformed encoding sequences.</summary>
    internal long BytesRead { get; private set; }

    /// <summary>Gets whether this decoder stream remains available for reading.</summary>
    public override bool CanRead => !_disposed;

    /// <summary>Gets false because source positions never enter the ordinary payload fingerprint.</summary>
    public override bool CanSeek => false;

    /// <summary>Gets false because a text input cannot be modified through this wrapper.</summary>
    public override bool CanWrite => false;

    /// <summary>Rejects extent queries, including for borrowed forward-only sources.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Rejects cursor queries and mutations; source consumption is strictly sequential.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Reads a validated array segment through the bounded span implementation.</summary>
    /// <param name="buffer">Borrowed writable destination.</param>
    /// <param name="offset">First destination byte.</param>
    /// <param name="count">Maximum destination extent.</param>
    /// <returns>The complete bounded fragment, or zero at EOF.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Fills a bounded request or reaches EOF, hashing each actual read before decoding can alter it.</summary>
    /// <param name="buffer">Borrowed destination, never retained.</param>
    /// <returns>The number of raw bytes written; an empty request does not establish EOF.</returns>
    /// <exception cref="ObjectDisposedException">The wrapper was disposed.</exception>
    /// <exception cref="InvalidOperationException">The complete digest was already obtained.</exception>
    /// <exception cref="EndOfStreamException">The source ends before its captured positive extent.</exception>
    /// <exception cref="OperationCanceledException">The transcript lifetime is canceled.</exception>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_completed)
        {
            throw new InvalidOperationException("The text input hash has already been completed.");
        }

        CheckCancellation();
        var count = Math.Min(buffer.Length, MaximumReadBytes);
        if (count > 0 && length is { } extent)
        {
            count = (int)Math.Min(count, extent - BytesRead);
            if (count == 0)
            {
                _atEnd = true;
            }
        }

        if (count > 0 && maximumBytes is { } limit)
        {
            count = (int)Math.Min(count, limit - BytesRead);
            if (count == 0 && !_atEnd)
            {
                Span<byte> extra = stackalloc byte[1];
                var read = source.Read(extra);
                CheckCancellation();
                if (read != 0)
                {
                    throw new NotSupportedException("The encoded source exceeds the input byte budget.");
                }

                _atEnd = true;
            }
        }

        var total = 0;
        while (total < count && !_atEnd)
        {
            CheckCancellation();
            var read = source.Read(buffer.Slice(total, count - total));
            CheckCancellation();
            if (read == 0)
            {
                if (length is not null)
                {
                    throw new EndOfStreamException("The encoded text file was truncated while reading.");
                }

                _atEnd = true;
                break;
            }

            _hash.AppendData(buffer.Slice(total, read));
            BytesRead = checked(BytesRead + read);
            total += read;
        }

        return total;
    }

    /// <summary>Copies the raw SHA-256 only after a nonempty read reaches EOF or the captured file boundary.</summary>
    /// <param name="destination">Storage for the 32-byte digest.</param>
    /// <exception cref="InvalidOperationException">The input boundary was not reached or the digest was already copied.</exception>
    internal void CompleteHash(Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        CheckCancellation();
        if (!_atEnd || _completed)
        {
            throw new InvalidOperationException("The text input has not completed one full read.");
        }

        _hash.GetHashAndReset(destination);
        _completed = true;
    }

    /// <summary>Checks the independent operation and borrowed transcript lifetimes without linking their owners.</summary>
    private void CheckCancellation()
    {
        cancellationToken.ThrowIfCancellationRequested();
        fingerprint?.ThrowIfCancellationRequested();
    }

    /// <summary>Performs no work because this read-only stream buffers no writes.</summary>
    public override void Flush()
    {
    }

    /// <summary>Rejects seeking without touching the borrowed input.</summary>
    /// <param name="offset">Unsupported displacement.</param>
    /// <param name="origin">Unsupported origin.</param>
    /// <returns>No value because seeking is unsupported.</returns>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects changes to the borrowed input's length.</summary>
    /// <param name="value">Unsupported extent.</param>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Rejects writes without modifying the borrowed input.</summary>
    /// <param name="buffer">Unsupported source bytes.</param>
    /// <param name="offset">Unsupported source offset.</param>
    /// <param name="count">Unsupported source count.</param>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <summary>Releases only this wrapper's hash; the caller retains ownership of the source and transcript.</summary>
    /// <param name="disposing">True for explicit managed retirement.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _hash.Dispose();
        }

        base.Dispose(disposing);
    }
}
