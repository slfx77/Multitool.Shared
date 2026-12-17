// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Streams original source values and bounds all package bytes before they reach borrowed archive entries.</summary>
internal static class BlenderPackageSourceSnapshot
{
    internal const string EntryName = "source/model-document.json";
    internal const long MaximumBytes = 128L * 1024 * 1024;
    internal const int MaximumJsonBytes = 4 * 1024 * 1024;
    private const int ChunkBytes = 65536;
    private const int MaximumEntries = 16384;
    private const int MaximumChunks = 16384;

    /// <summary>Retains the exact immutable writer-input document, never a prepared mesh or selected image projection.</summary>
    internal static BlenderPackageEntry CreateEntry(ModelDocument document)
    {
        return new BlenderPackageEntry(EntryName, (stream, token) =>
        {
            ModelDocumentJsonWriter.Write(stream, document, token);
            return ValueTask.CompletedTask;
        }, false, document);
    }

    /// <summary>Shares one bounded byte/chunk allowance across every manifest, source, geometry and image entry.</summary>
    internal sealed class Budget
    {
        private readonly long _indexBaseBytes;
        private readonly long _maximumBytes;
        private long _bytes;
        private long _chunks;

        /// <summary>Checks names/counts before output creation; a smaller byte limit supplies a bounded test seam.</summary>
        internal Budget(IEnumerable<string> paths, CancellationToken token, long maximumBytes = MaximumBytes)
        {
            if (maximumBytes is < 1 or > MaximumBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            }

            _maximumBytes = maximumBytes;
            long indexBytes = 128;
            var identities = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in paths)
            {
                token.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(path) || path.Length > 1024 || !identities.Add(path) ||
                    identities.Count > MaximumEntries)
                {
                    throw new NotSupportedException("Source carrier member names/counts exceed their bounded domain.");
                }

                // Worst-case JSON UTF-16 escaping plus fixed entry metadata, before any Text chunk names exist.
                indexBytes += (long)path.Length * 6 + 182;
                if (indexBytes > MaximumJsonBytes)
                {
                    throw new NotSupportedException("Source carrier member index exceeds 4 MiB.");
                }
            }

            _indexBaseBytes = indexBytes;
        }

        /// <summary>Borrows one destination; disposing the adapter never closes the archive-owned stream.</summary>
        internal Stream Borrow(Stream destination, CancellationToken token, long maximumEntryBytes = MaximumBytes)
        {
            return new BoundedStream(this, destination, maximumEntryBytes, token);
        }

        /// <summary>Charges before writing; neither byte totals nor Base64/Text chunk metadata can exceed the importer limits.</summary>
        private void Charge(long oldLength, int count)
        {
            var addedChunks = (oldLength + count + ChunkBytes - 1) / ChunkBytes -
                              (oldLength + ChunkBytes - 1) / ChunkBytes;
            if (count > _maximumBytes - _bytes || addedChunks > MaximumChunks - _chunks ||
                _indexBaseBytes + (_chunks + addedChunks) * 48 > MaximumJsonBytes)
            {
                throw new NotSupportedException(
                    "Source carrier package exceeds its aggregate byte, chunk or index allowance.");
            }

            _bytes += count;
            _chunks += addedChunks;
        }

        /// <summary>Applies aggregate and per-member bounds without retaining another payload buffer.</summary>
        private sealed class BoundedStream(
            Budget owner,
            Stream destination,
            long maximumEntryBytes,
            CancellationToken token) : Stream
        {
            private bool _disposed;
            private long _length;

            /// <summary>Reports that this write-only adapter does not support reading.</summary>
            public override bool CanRead => false;

            /// <summary>Reports that this adapter cannot reposition the borrowed destination.</summary>
            public override bool CanSeek => false;

            /// <summary>Reports whether the adapter is open and its borrowed destination reports write support.</summary>
            /// <remarks>This capability check does not test the remaining byte allowance or cancellation.</remarks>
            public override bool CanWrite => !_disposed && destination.CanWrite;

            /// <summary>Rejects length queries rather than exposing the adapter's charged byte count.</summary>
            /// <exception cref="NotSupportedException">Always thrown.</exception>
            public override long Length => throw new NotSupportedException();

            /// <summary>Rejects both position queries and changes on this sequential write adapter.</summary>
            /// <exception cref="NotSupportedException">Always thrown by either accessor.</exception>
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            /// <summary>Checks disposal, package cancellation and both byte allowances before charging an upcoming write.</summary>
            /// <param name="count">The nonnegative number of bytes supplied by a write operation.</param>
            /// <exception cref="ObjectDisposedException">This adapter has been disposed.</exception>
            /// <exception cref="OperationCanceledException">The captured package token requests cancellation.</exception>
            /// <exception cref="NotSupportedException">The member or shared byte, chunk or index allowance would be exceeded.</exception>
            /// <remarks>Writes no output. Successful charges remain consumed if the later destination write fails or is canceled.</remarks>
            private void Charge(int count)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                token.ThrowIfCancellationRequested();
                if (count > maximumEntryBytes - _length)
                {
                    throw new NotSupportedException("Source carrier member exceeds its byte allowance.");
                }

                owner.Charge(_length, count);
                _length += count;
            }

            /// <summary>Forwards a borrowed array slice through the checked synchronous write path.</summary>
            /// <param name="buffer">Source bytes that must remain valid until this call returns.</param>
            /// <param name="offset">Start of the requested slice.</param>
            /// <param name="count">Number of bytes to charge and write.</param>
            public override void Write(byte[] buffer, int offset, int count)
            {
                Write(buffer.AsSpan(offset, count));
            }

            /// <summary>Charges the supplied bytes and writes them directly to the borrowed destination.</summary>
            /// <param name="buffer">Source bytes borrowed until the synchronous write returns.</param>
            /// <remarks>Checks package cancellation before the destination call. A failed or partial write does not refund the charge.</remarks>
            public override void Write(ReadOnlySpan<byte> buffer)
            {
                Charge(buffer.Length);
                destination.Write(buffer);
            }

            /// <summary>Charges the supplied bytes and delegates their asynchronous write without copying or owning the buffer.</summary>
            /// <param name="buffer">Source bytes that must remain valid until the returned operation completes.</param>
            /// <param name="cancellationToken">Checked before admission and forwarded to the destination write.</param>
            /// <returns>The borrowed destination's write completion.</returns>
            /// <remarks>
            ///     The captured package token is checked before delegation; it is not linked to the per-call token.
            ///     Failure or cancellation after charging does not refund the allowance.
            /// </remarks>
            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Charge(buffer.Length);
                return destination.WriteAsync(buffer, cancellationToken);
            }

            /// <summary>Forwards a borrowed array slice through the checked asynchronous write path.</summary>
            /// <param name="buffer">Source bytes that must remain valid until the returned task completes.</param>
            /// <param name="offset">Start of the requested slice.</param>
            /// <param name="count">Number of bytes to charge and write.</param>
            /// <param name="cancellationToken">Checked before admission and forwarded to the destination write.</param>
            /// <returns>Completion of the delegated write; the adapter retains no payload copy.</returns>
            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
            }

            /// <summary>Checks disposal and package cancellation before synchronously flushing the borrowed destination.</summary>
            /// <remarks>The adapter has no payload buffer of its own, and flushing does not change its charged allowance.</remarks>
            public override void Flush()
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                token.ThrowIfCancellationRequested();
                destination.Flush();
            }

            /// <summary>Checks disposal and package cancellation before delegating a flush to the borrowed destination.</summary>
            /// <param name="cancellationToken">Forwarded to the destination, which controls cancellation of its flush.</param>
            /// <returns>The borrowed destination's flush completion.</returns>
            /// <remarks>The captured package token is checked only before delegation; it is not linked to the supplied token.</remarks>
            public override Task FlushAsync(CancellationToken cancellationToken)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                token.ThrowIfCancellationRequested();
                return destination.FlushAsync(cancellationToken);
            }

            /// <summary>Rejects reads without accessing the borrowed destination.</summary>
            /// <param name="buffer">Unused destination buffer.</param>
            /// <param name="offset">Unused destination offset.</param>
            /// <param name="count">Unused requested byte count.</param>
            /// <returns>No value; this operation always throws.</returns>
            /// <exception cref="NotSupportedException">Always thrown.</exception>
            public override int Read(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            /// <summary>Rejects repositioning without accessing the borrowed destination.</summary>
            /// <param name="offset">Unused seek offset.</param>
            /// <param name="origin">Unused seek origin.</param>
            /// <returns>No value; this operation always throws.</returns>
            /// <exception cref="NotSupportedException">Always thrown.</exception>
            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            /// <summary>Rejects resizing without modifying the borrowed destination.</summary>
            /// <param name="value">Unused requested length.</param>
            /// <exception cref="NotSupportedException">Always thrown.</exception>
            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            /// <summary>Marks this adapter disposed without flushing or closing the borrowed destination.</summary>
            /// <param name="disposing">Forwarded to the base implementation; either value marks this adapter disposed.</param>
            /// <remarks>Does not await pending writes or refund charged allowance. The caller retains destination ownership.</remarks>
            protected override void Dispose(bool disposing)
            {
                _disposed = true;
                base.Dispose(disposing);
            }
        }
    }
}
