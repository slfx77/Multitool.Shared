// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.IO.Compression;
using System.Text;
using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Presentation.Reports;

/// <summary>Prepares one generated report for bounded, read-only text preview and search.</summary>
public static class ReportContent
{
    private const int BlockSize = 64 * 1024;
    private const int CompressedMemoryLimit = 1024 * 1024;
    private const long MaximumBytes = 512L * 1024 * 1024;

    /// <summary>Writes the report to a borrowed stream as UTF-8 without a byte order mark.</summary>
    public static void WriteUtf8(ReportEntry entry, Stream output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();
        using var writer = new StreamWriter(output, new UTF8Encoding(false), bufferSize: 4096, leaveOpen: true);
        entry.Write(writer, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        writer.Flush();
    }

    /// <summary>
    ///     Opens the application's existing report when available. Otherwise compresses small generated reports
    ///     in memory or regenerates larger ones in a private temporary snapshot. The caller owns the returned source.
    /// </summary>
    public static IByteSource Prepare(ReportEntry entry, CancellationToken sourceCancellation = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.OpenPreview is { } open)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sourceCancellation.ThrowIfCancellationRequested();
            return open(sourceCancellation) ?? throw new InvalidOperationException("The report preview reader is missing.");
        }

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(sourceCancellation, cancellationToken);
        var token = lifetime.Token;
        using var buffer = new CompressedWriter(token);
        try
        {
            WriteUtf8(entry, buffer, token);
            buffer.Complete();
            return new ReportBytes(buffer.Length, buffer.Blocks.ToArray(), null, sourceCancellation);
        }
        catch (CompressedBudgetExceededException)
        {
            var snapshot = SeekableInputSnapshot.CreateGenerated((output, current) => WriteUtf8(entry, output, current),
                MaximumBytes, token);
            return new ReportBytes(snapshot.Length, [], snapshot, sourceCancellation);
        }
    }

    private sealed class CompressedBudgetExceededException : IOException { }

    private sealed class CompressedWriter(CancellationToken cancellationToken) : Stream
    {
        private readonly byte[] _block = new byte[BlockSize];
        private readonly byte[] _compressed = new byte[BrotliEncoder.GetMaxCompressedLength(BlockSize)];
        private int _pending;
        private int _compressedBytes;
        private long _length;
        private bool _budgetExceeded;

        internal List<byte[]> Blocks { get; } = [];
        public override long Length => _length;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Position { get => _length; set => throw new NotSupportedException(); }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_budgetExceeded) throw new CompressedBudgetExceededException();
            if (buffer.Length > MaximumBytes - _length)
            {
                throw new NotSupportedException($"A report may contain at most {MaximumBytes} UTF-8 bytes.");
            }

            while (!buffer.IsEmpty)
            {
                var count = Math.Min(buffer.Length, BlockSize - _pending);
                buffer[..count].CopyTo(_block.AsSpan(_pending));
                _pending += count;
                _length += count;
                buffer = buffer[count..];
                if (_pending == BlockSize) StoreBlock();
            }
        }

        internal void Complete()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_budgetExceeded) throw new CompressedBudgetExceededException();
            if (_pending > 0) StoreBlock();
        }

        private void StoreBlock()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!BrotliEncoder.TryCompress(_block.AsSpan(0, _pending), _compressed, out var size, quality: 3, window: 17))
            {
                throw new InvalidOperationException("Could not compress a report block into its bounded buffer.");
            }

            if (size > CompressedMemoryLimit - _compressedBytes)
            {
                _budgetExceeded = true;
                Blocks.Clear();
                throw new CompressedBudgetExceededException();
            }

            Blocks.Add(_compressed.AsSpan(0, size).ToArray());
            _compressedBytes += size;
            _pending = 0;
        }

        public override void Flush() => cancellationToken.ThrowIfCancellationRequested();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    private sealed class ReportBytes(long length, byte[][] blocks, SeekableInputSnapshot? snapshot,
        CancellationToken sourceCancellation) : IByteSource
    {
        private int _disposed;

        public long Length => length;
        public ByteSourceAccess Access => ByteSourceAccess.RandomAccess;
        public CancellationToken SourceCancellation => sourceCancellation;

        public ValueTask<int> ReadAsync(long offset, Memory<byte> destination, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, length);
            sourceCancellation.ThrowIfCancellationRequested();
            cancellationToken.ThrowIfCancellationRequested();
            var count = (int)Math.Min(destination.Length, length - offset);
            if (count == 0) return ValueTask.FromResult(0);
            return snapshot is null
                ? ValueTask.FromResult(ReadMemory(offset, destination.Span[..count], cancellationToken))
                : ReadTemporaryAsync(snapshot, offset, destination[..count], cancellationToken);
        }

        private int ReadMemory(long offset, Span<byte> destination, CancellationToken cancellationToken)
        {
            var scratch = ArrayPool<byte>.Shared.Rent(BlockSize);
            try
            {
                var copied = 0;
                while (copied < destination.Length)
                {
                    sourceCancellation.ThrowIfCancellationRequested();
                    cancellationToken.ThrowIfCancellationRequested();
                    var index = (int)(offset / BlockSize);
                    var within = (int)(offset % BlockSize);
                    if (!BrotliDecoder.TryDecompress(blocks[index], scratch.AsSpan(0, BlockSize), out var decoded) ||
                        decoded != Math.Min(BlockSize, length - (long)index * BlockSize))
                    {
                        throw new InvalidDataException("Could not decode an in-memory report block.");
                    }

                    var take = Math.Min(destination.Length - copied, decoded - within);
                    scratch.AsSpan(within, take).CopyTo(destination[copied..]);
                    copied += take;
                    offset += take;
                }

                return copied;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(scratch);
            }
        }

        private async ValueTask<int> ReadTemporaryAsync(SeekableInputSnapshot input, long offset,
            Memory<byte> destination, CancellationToken cancellationToken)
        {
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(sourceCancellation, cancellationToken);
            await using var reader = input.OpenRead(offset, destination.Length, lifetime.Token);
            await reader.ReadExactlyAsync(destination, lifetime.Token).ConfigureAwait(false);
            return destination.Length;
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0) snapshot?.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
