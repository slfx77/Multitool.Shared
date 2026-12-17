// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     A byte source over an <see cref="AssetContentReader" />, for browser assets, archive entries and nested entries
///     that a host reads through a leased stream.
/// </summary>
/// <remarks>
///     The source owns the reader and uses it unchanged. A read larger than
///     <see cref="AssetContentReader.MaximumReadBytes" /> is split into reader calls of at most that size. The reader
///     serializes its calls, seeks when its stream can seek and otherwise reopens the stream and replays it from the
///     start when a read moves backward, so <see cref="Access" /> is always
///     <see cref="ByteSourceAccess.ForwardReplay" />, the conservative value. Disposal disposes the reader, which cancels
///     and drains the reads it admitted before it closes its stream and releases its lease.
/// </remarks>
public sealed class AssetContentByteSource : IByteSource
{
    private readonly AssetContentReader _reader;
    private int _disposed;

    /// <summary>Takes ownership of a reader.</summary>
    /// <param name="reader">The reader whose declared length becomes the source length; disposed with this source.</param>
    /// <exception cref="ArgumentNullException">The reader is null.</exception>
    public AssetContentByteSource(AssetContentReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        _reader = reader;
    }

    /// <summary>The reader's declared length, which the host took from decoded bytes, never from a stored size.</summary>
    public long Length => _reader.Length;

    /// <summary>Always <see cref="ByteSourceAccess.ForwardReplay" />: a backward read may reopen and replay the stream.</summary>
    public ByteSourceAccess Access => ByteSourceAccess.ForwardReplay;

    /// <summary>The reader's source-retirement token, canceled when the browser snapshot or input owner retires.</summary>
    public CancellationToken SourceCancellation => _reader.SourceCancellation;

    /// <summary>Copies up to destination.Length bytes starting at offset; short only at Length.</summary>
    /// <param name="offset">The first byte to copy, from zero through <see cref="Length" />.</param>
    /// <param name="destination">The caller's buffer; its length bounds the read and may exceed 64 KiB.</param>
    /// <param name="cancellationToken">Cancels this read without retiring the source.</param>
    /// <returns>
    ///     min(destination.Length, Length - offset), or a canceled result when the call or the source was canceled.
    ///     An empty read opens no stream.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative or greater than <see cref="Length" />.</exception>
    /// <exception cref="ObjectDisposedException">The source was disposed.</exception>
    /// <exception cref="IOException">The reader's stream ended before the declared length.</exception>
    public ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, Length);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<int>(cancellationToken);
        }

        if (SourceCancellation.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<int>(SourceCancellation);
        }

        var count = (int)Math.Min(destination.Length, Length - offset);
        return count == 0
            ? ValueTask.FromResult(0)
            : new ValueTask<int>(ReadPagesAsync(offset, destination[..count], cancellationToken));
    }

    /// <summary>Rejects later reads and disposes the reader, which drains its admitted reads first.</summary>
    /// <returns>
    ///     The reader's retirement. Repeated calls return the same retirement; after a failed stream or lease release a
    ///     later call retries it.
    /// </returns>
    public ValueTask DisposeAsync()
    {
        Volatile.Write(ref _disposed, 1);
        return _reader.DisposeAsync();
    }

    /// <summary>Fills the destination with reader pages of at most 64 KiB each, in order.</summary>
    private async Task<int> ReadPagesAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
    {
        var filled = 0;
        while (filled < destination.Length)
        {
            var count = Math.Min(AssetContentReader.MaximumReadBytes, destination.Length - filled);
            var page = await _reader.ReadAsync(offset + filled, count, cancellationToken).ConfigureAwait(false);
            if (page.Bytes.Length != count)
            {
                throw new IOException("The asset reader returned a short page before the declared length.");
            }

            page.Bytes.CopyTo(destination[filled..]);
            filled += count;
        }

        return filled;
    }
}
