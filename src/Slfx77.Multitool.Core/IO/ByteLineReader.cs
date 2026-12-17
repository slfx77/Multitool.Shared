// SPDX-License-Identifier: 0BSD

using System.Buffers;

namespace Slfx77.Multitool.Core.IO;

/// <summary>Enumerates original byte lines using LF as the only separator, without decoding or buffering the whole input.</summary>
public static class ByteLineReader
{
    private const int ReadBufferSize = 4096;

    /// <summary>
    ///     Reads from the stream's current position and returns an independently owned byte array for each LF-delimited
    ///     line.
    /// </summary>
    /// <param name="source">A borrowed readable stream; seeking, length and position properties are not required.</param>
    /// <param name="cancellationToken">Cancels between bounded reads, during long-line copying and before each publication.</param>
    /// <returns>
    ///     A lazy sequence preserving every byte except separating LF bytes. Empty input yields one empty line,
    ///     and a final LF yields a trailing empty line, matching the boundary behavior of splitting a string on LF.
    /// </returns>
    /// <remarks>
    ///     CR, NUL, byte-order marks and all other bytes are preserved. The caller must serialize access to the
    ///     borrowed stream and dispose the enumerator when stopping early. Enumeration leaves the stream open, including
    ///     cancellation and failure. Buffered reads can advance the source beyond the last yielded line by at most one
    ///     4 KiB read. Rented buffers are returned on completion, disposal or failure; yielded arrays are never reused or
    ///     modified by this reader. Work is linear in consumed bytes, with amortized line-buffer growth. Auxiliary storage
    ///     is O(longest line + 4096), excluding arrays retained by the caller. There is no format-specific line-size cap.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before or during enumeration.</exception>
    /// <exception cref="IOException">The source fails while reading.</exception>
    /// <exception cref="NotSupportedException">The source does not support synchronous reading.</exception>
    /// <exception cref="ObjectDisposedException">The source has been disposed.</exception>
    /// <exception cref="OverflowException">A line's length cannot be represented by a signed 32-bit array index.</exception>
    public static IEnumerable<byte[]> ReadLines(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        return Enumerate(source, cancellationToken);
    }

    /// <summary>
    ///     Owns the pooled read and accumulation buffers for one enumeration, preserving short-read and final-empty
    ///     semantics.
    /// </summary>
    /// <param name="source">The caller's current readable stream.</param>
    /// <param name="token">Cancellation checked before and after every synchronous read and before every yield.</param>
    /// <returns>Owned line arrays with separator LF bytes omitted.</returns>
    private static IEnumerable<byte[]> Enumerate(Stream source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var readBuffer = ArrayPool<byte>.Shared.Rent(ReadBufferSize);
        byte[]? lineBuffer = null;
        var lineLength = 0;
        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var count = source.Read(readBuffer, 0, ReadBufferSize);
                token.ThrowIfCancellationRequested();
                if (count == 0)
                {
                    var last = Snapshot(lineBuffer, lineLength, token);
                    token.ThrowIfCancellationRequested();
                    yield return last;
                    yield break;
                }

                var offset = 0;
                while (offset < count)
                {
                    token.ThrowIfCancellationRequested();
                    var separator = Array.IndexOf(readBuffer, (byte)'\n', offset, count - offset);
                    var end = separator < 0 ? count : separator;
                    Append(ref lineBuffer, ref lineLength, readBuffer, offset, end - offset, token);
                    offset = separator < 0 ? count : separator + 1;
                    if (separator < 0)
                    {
                        continue;
                    }

                    var line = Snapshot(lineBuffer, lineLength, token);
                    lineLength = 0;
                    token.ThrowIfCancellationRequested();
                    yield return line;
                }
            }
        }
        finally
        {
            if (lineBuffer is not null)
            {
                ArrayPool<byte>.Shared.Return(lineBuffer);
            }

            ArrayPool<byte>.Shared.Return(readBuffer);
        }
    }

    /// <summary>
    ///     Appends one bounded read segment, geometrically growing owned pooled storage without dropping accumulated
    ///     bytes.
    /// </summary>
    /// <param name="buffer">The current rented line storage, replaced only after a successful growth copy.</param>
    /// <param name="length">The initialized prefix length, advanced only after a successful append.</param>
    /// <param name="input">The current rented read chunk.</param>
    /// <param name="offset">The start of the segment in that chunk.</param>
    /// <param name="count">The number of nonseparator bytes to append.</param>
    /// <param name="token">Cancellation checked before allocation and throughout any long growth copy.</param>
    private static void Append(ref byte[]? buffer, ref int length, byte[] input, int offset, int count,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count == 0)
        {
            return;
        }

        var required = checked(length + count);
        if (buffer is null || required > buffer.Length)
        {
            var capacity = ReadBufferSize;
            if (buffer is not null)
            {
                capacity = buffer.Length <= Array.MaxLength / 2 ? checked(buffer.Length * 2) : Array.MaxLength;
            }

            var replacement = ArrayPool<byte>.Shared.Rent(Math.Max(required, capacity));
            try
            {
                if (buffer is not null)
                {
                    Copy(buffer, 0, replacement, 0, length, token);
                }
            }
            catch
            {
                ArrayPool<byte>.Shared.Return(replacement);
                throw;
            }

            if (buffer is not null)
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            buffer = replacement;
        }

        Copy(input, offset, buffer, length, count, token);
        length = required;
    }

    /// <summary>Copies only initialized line bytes into output storage that will never be returned to the pool.</summary>
    /// <param name="buffer">The rented initialized prefix, or null for an empty line.</param>
    /// <param name="length">The exact output byte count.</param>
    /// <param name="token">Cancellation checked before allocation and between bounded copy segments.</param>
    /// <returns>An independently owned output array, or the immutable empty array.</returns>
    private static byte[] Snapshot(byte[]? buffer, int length, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (length == 0)
        {
            return [];
        }

        var result = new byte[length];
        Copy(buffer!, 0, result, 0, length, token);
        return result;
    }

    /// <summary>Copies initialized bytes in bounded segments so long-line growth and publication remain cancellable.</summary>
    /// <param name="source">The initialized source array.</param>
    /// <param name="sourceOffset">The first source byte.</param>
    /// <param name="destination">The owned destination array.</param>
    /// <param name="destinationOffset">The first destination byte.</param>
    /// <param name="count">The total byte count to copy.</param>
    /// <param name="token">Cancellation checked between segments and after the final copy.</param>
    private static void Copy(byte[] source, int sourceOffset, byte[] destination, int destinationOffset,
        int count, CancellationToken token)
    {
        while (count > 0)
        {
            token.ThrowIfCancellationRequested();
            var segment = Math.Min(count, ReadBufferSize);
            Buffer.BlockCopy(source, sourceOffset, destination, destinationOffset, segment);
            sourceOffset += segment;
            destinationOffset += segment;
            count -= segment;
        }

        token.ThrowIfCancellationRequested();
    }
}
