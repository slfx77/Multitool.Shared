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
    internal static BlenderPackageEntry CreateEntry(ModelDocument document) => new(EntryName, (stream, token) =>
    {
        ModelDocumentJsonWriter.Write(stream, document, token);
        return ValueTask.CompletedTask;
    }, false);

    /// <summary>Shares one bounded byte/chunk allowance across every manifest, source, geometry and image entry.</summary>
    internal sealed class Budget
    {
        private readonly long _maximumBytes;
        private readonly long _indexBaseBytes;
        private long _bytes;
        private long _chunks;

        /// <summary>Checks names/counts before output creation; a smaller byte limit supplies a bounded test seam.</summary>
        internal Budget(IEnumerable<string> paths, CancellationToken token, long maximumBytes = MaximumBytes)
        {
            if (maximumBytes is < 1 or > MaximumBytes) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            _maximumBytes = maximumBytes;
            long indexBytes = 128;
            var identities = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in paths)
            {
                token.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(path) || path.Length > 1024 || !identities.Add(path) || identities.Count > MaximumEntries)
                    throw new NotSupportedException("Source carrier member names/counts exceed their bounded domain.");
                // Worst-case JSON UTF-16 escaping plus fixed entry metadata, before any Text chunk names exist.
                indexBytes += (long)path.Length * 6 + 182;
                if (indexBytes > MaximumJsonBytes)
                    throw new NotSupportedException("Source carrier member index exceeds 4 MiB.");
            }
            _indexBaseBytes = indexBytes;
        }

        /// <summary>Borrows one destination; disposing the adapter never closes the archive-owned stream.</summary>
        internal Stream Borrow(Stream destination, CancellationToken token, long maximumEntryBytes = MaximumBytes) =>
            new BoundedStream(this, destination, maximumEntryBytes, token);

        /// <summary>Charges before writing; neither byte totals nor Base64/Text chunk metadata can exceed the importer limits.</summary>
        private void Charge(long oldLength, int count)
        {
            var addedChunks = (oldLength + count + ChunkBytes - 1) / ChunkBytes - (oldLength + ChunkBytes - 1) / ChunkBytes;
            if (count > _maximumBytes - _bytes || addedChunks > MaximumChunks - _chunks ||
                _indexBaseBytes + (_chunks + addedChunks) * 48 > MaximumJsonBytes)
                throw new NotSupportedException("Source carrier package exceeds its aggregate byte, chunk or index allowance.");
            _bytes += count;
            _chunks += addedChunks;
        }

        /// <summary>Applies aggregate and per-member bounds without retaining another payload buffer.</summary>
        private sealed class BoundedStream(Budget owner, Stream destination, long maximumEntryBytes, CancellationToken token) : Stream
        {
            private long _length;
            private bool _disposed;

            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => !_disposed && destination.CanWrite;
            public override long Length => throw new NotSupportedException();
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            private void Charge(int count)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                token.ThrowIfCancellationRequested();
                if (count > maximumEntryBytes - _length)
                    throw new NotSupportedException("Source carrier member exceeds its byte allowance.");
                owner.Charge(_length, count);
                _length += count;
            }

            public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

            public override void Write(ReadOnlySpan<byte> buffer)
            {
                Charge(buffer.Length);
                destination.Write(buffer);
            }

            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Charge(buffer.Length);
                return destination.WriteAsync(buffer, cancellationToken);
            }

            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
                WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

            public override void Flush()
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                token.ThrowIfCancellationRequested();
                destination.Flush();
            }

            public override Task FlushAsync(CancellationToken cancellationToken)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                token.ThrowIfCancellationRequested();
                return destination.FlushAsync(cancellationToken);
            }

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                _disposed = true;
                base.Dispose(disposing);
            }
        }
    }
}
