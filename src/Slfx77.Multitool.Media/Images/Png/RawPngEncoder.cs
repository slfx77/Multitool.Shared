// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Encodes borrowed RGB24, RGBA8 and ordinary-array RGBA16 pixels with Paeth and the bounded-IDAT kernel.</summary>
/// <remarks>
///     Adapted from BethesdaMultitool Core/Imaging/TruecolorPngStreamWriter's straight-byte/chunk kernel.
///     Retains the former normalized raw wrapper's Paeth/Optimal policy and generated default physical density;
///     no image decoding, authored-metadata processing or color transformation.
///     Two row buffers, one at-most-one-MiB IDAT buffer and zlib workspace are retained. The caller owns pixels/output.
///     PNG bytes may differ from the previous ImageSharp encoding; decoded samples retain their exact channel precision.
/// </remarks>
internal static class RawPngEncoder
{
    private const int MaximumChunkBytes = 1024 * 1024;
    private const int CancellationBlockBytes = 16384;
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] Ihdr = "IHDR"u8.ToArray();
    private static readonly byte[] Phys = "pHYs"u8.ToArray();
    // Preserve the former raw ImageSharp wrapper's default 96-dpi physical density, rounded to pixels/metre.
    // Exact ancillary parity is a differential qualification gate, not inferred from pixel equality.
    private static readonly byte[] PhysicalDensity = [0, 0, 14, 196, 0, 0, 14, 196, 1];
    private static readonly byte[] Idat = "IDAT"u8.ToArray();
    private static readonly byte[] Iend = "IEND"u8.ToArray();
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <summary>Writes noninterlaced RGBA8 without owning the source pixels or destination.</summary>
    /// <param name="image">Stable top-left-origin straight-alpha RGBA8, including colors under zero alpha.</param>
    /// <param name="destination">Writable borrowed output; a failure may leave partial PNG bytes.</param>
    /// <param name="cancellationToken">Cancellation during filtering, compression and physical output.</param>
    /// <returns>Completion after the complete PNG has been written.</returns>
    internal static Task EncodeAsync(DecodedImage image, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);
        return EncodeCoreAsync(image.Width, image.Height, image.Pixels, 4, destination, cancellationToken);
    }

    /// <summary>Writes an exact RGB24 prefix directly, without adding an alpha channel or expanding the source.</summary>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <param name="pixels">Exactly three stable row-major RGB bytes per pixel.</param>
    /// <param name="destination">Writable borrowed output; a failure may leave partial PNG bytes.</param>
    /// <param name="cancellationToken">Cancellation during filtering, compression and physical output.</param>
    /// <returns>Completion after the complete RGB8 PNG has been written.</returns>
    internal static Task EncodeRgbAsync(int width, int height, ReadOnlyMemory<byte> pixels, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (checked(width * height * 3) != pixels.Length)
        {
            throw new ArgumentException("The RGB buffer does not match the image dimensions.", nameof(pixels));
        }
        return EncodeCoreAsync(width, height, pixels, 3, destination, cancellationToken);
    }

    /// <summary>Writes proven ordinary-array little-endian RGBA16 as PNG big-endian samples without a whole-image copy.</summary>
    /// <param name="image">Validated dimensions and stable little-endian RGBA16 description.</param>
    /// <param name="pixels">Exact ordinary-array slice admitted before this call; no memory-manager owner is borrowed.</param>
    /// <param name="destination">Writable borrowed output; a failure may leave partial PNG bytes.</param>
    /// <param name="cancellationToken">Cancellation during bounded filtering, compression and physical output.</param>
    /// <returns>Completion after the complete RGBA16 PNG has been written.</returns>
    internal static Task EncodeRgba16Async(Rgba16Image image, ArraySegment<byte> pixels, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (pixels.Array is null || pixels.Count != image.Pixels.Length)
        {
            throw new ArgumentException("The RGBA16 array slice does not match the image description.", nameof(pixels));
        }
        return EncodeCoreAsync(image.Width, image.Height, pixels.AsMemory(), 8, destination, cancellationToken);
    }

    /// <summary>Uses the same Paeth/Optimal, default-density and borrowed-output policy for the three fixed raw layouts.</summary>
    private static async Task EncodeCoreAsync(int width, int height, ReadOnlyMemory<byte> pixels, int bytesPerPixel,
        Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
            throw new ArgumentException("The PNG destination must be writable.", nameof(destination));
        cancellationToken.ThrowIfCancellationRequested();
        var rowBytes = checked(width * bytesPerPixel);
        var previous = new byte[rowBytes];
        var filtered = new byte[checked(rowBytes + 1)];
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = bytesPerPixel == 8 ? (byte)16 : (byte)8;
        header[9] = bytesPerPixel == 3 ? (byte)2 : (byte)6;
        await WriteOutputAsync(destination, Signature, cancellationToken).ConfigureAwait(false);
        await WriteChunkAsync(destination, Ihdr, header, cancellationToken).ConfigureAwait(false);
        await WriteChunkAsync(destination, Phys, PhysicalDensity, cancellationToken).ConfigureAwait(false);

        // Preserve a bounded chunk kernel without charging a complete MiB to every one-pixel normalization.
        var chunkBytes = Math.Clamp(pixels.Length, 1024, MaximumChunkBytes);
        using var chunks = new IdatStream(destination, chunkBytes, cancellationToken);
        ZLibStream? compressor = null;
        try
        {
            compressor = new ZLibStream(chunks, CompressionLevel.Optimal, leaveOpen: true);
            for (var row = 0; row < height; row++)
            {
                var source = pixels.Slice(checked(row * rowBytes), rowBytes);
                if (bytesPerPixel == 8)
                {
                    PrepareRgba16Row(source, previous, filtered, cancellationToken);
                }
                else
                {
                    PrepareRow(source, previous, filtered, bytesPerPixel, cancellationToken);
                }
                await compressor.WriteAsync(filtered, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            await compressor.DisposeAsync().ConfigureAwait(false);
            compressor = null;
            cancellationToken.ThrowIfCancellationRequested();
            await chunks.CompleteAsync().ConfigureAwait(false);
            await WriteChunkAsync(destination, Iend, ReadOnlyMemory<byte>.Empty, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception primary)
        {
            // A compressor may emit a footer while disposing. After a primary failure all such output is
            // discarded; cleanup cannot write more bytes to the failed/canceled borrowed destination.
            chunks.Abort();
            if (compressor is not null)
            {
                try { await compressor.DisposeAsync().ConfigureAwait(false); }
                catch (Exception cleanup)
                {
                    throw new AggregateException("PNG encoding and compressor cleanup failed.", primary, cleanup);
                }
            }

            throw;
        }
    }

    /// <summary>Applies PNG Paeth with the declared three- or four-byte pixel stride, retaining the previous row until filtering finishes.</summary>
    private static void PrepareRow(ReadOnlyMemory<byte> source, byte[] previous, byte[] filtered, int bytesPerPixel,
        CancellationToken cancellationToken)
    {
        var pixels = source.Span;
        filtered[0] = 4;
        for (var offset = 0; offset < pixels.Length; offset++)
        {
            if ((offset & (CancellationBlockBytes - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
            var left = offset < bytesPerPixel ? 0 : pixels[offset - bytesPerPixel];
            var above = previous[offset];
            var upperLeft = offset < bytesPerPixel ? 0 : previous[offset - bytesPerPixel];
            filtered[offset + 1] = unchecked((byte)(pixels[offset] - PaethPredictor(left, above, upperLeft)));
        }

        // A following cancellation block still needs the old upper-left bytes; copy only after all predictors finish.
        for (var offset = 0; offset < pixels.Length;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(CancellationBlockBytes, pixels.Length - offset);
            pixels.Slice(offset, count).CopyTo(previous.AsSpan(offset, count));
            offset += count;
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Filters big-endian RGBA16 bytes directly from little-endian source words with an eight-byte pixel stride.</summary>
    private static void PrepareRgba16Row(ReadOnlyMemory<byte> source, byte[] previous, byte[] filtered,
        CancellationToken cancellationToken)
    {
        var pixels = source.Span;
        filtered[0] = 4;
        for (var offset = 0; offset < pixels.Length; offset++)
        {
            // Preserve the public RGBA16 boundary of at most 1024 pixels between cancellation checks.
            if ((offset & 8191) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var sample = pixels[offset ^ 1];
            var left = offset < 8 ? 0 : pixels[(offset - 8) ^ 1];
            var above = previous[offset];
            var upperLeft = offset < 8 ? 0 : previous[offset - 8];
            filtered[offset + 1] = unchecked((byte)(sample - PaethPredictor(left, above, upperLeft)));
        }

        // Retain every old upper-left byte until the complete row has been filtered.
        for (var offset = 0; offset < pixels.Length; offset += 2)
        {
            if ((offset & 8191) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            previous[offset] = pixels[offset + 1];
            previous[offset + 1] = pixels[offset];
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Uses the PNG-specified nearest predictor, resolving equal distances as left, then above, then upper-left.</summary>
    private static int PaethPredictor(int left, int above, int upperLeft)
    {
        var estimate = left + above - upperLeft;
        var leftDistance = Math.Abs(estimate - left);
        var aboveDistance = Math.Abs(estimate - above);
        var upperLeftDistance = Math.Abs(estimate - upperLeft);
        if (leftDistance <= aboveDistance && leftDistance <= upperLeftDistance) return left;
        return aboveDistance <= upperLeftDistance ? above : upperLeft;
    }

    /// <summary>Writes one physical asynchronous segment and observes cancellation signaled by that write.</summary>
    private static async ValueTask WriteOutputAsync(Stream output, ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await output.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Writes one bounded PNG chunk without concatenating its type and payload.</summary>
    private static async ValueTask WriteChunkAsync(Stream output, byte[] type, ReadOnlyMemory<byte> data,
        CancellationToken cancellationToken)
    {
        var (header, trailer) = FrameChunk(type, data.Span, cancellationToken);
        await WriteOutputAsync(output, header, cancellationToken).ConfigureAwait(false);
        if (!data.IsEmpty) await WriteOutputAsync(output, data, cancellationToken).ConfigureAwait(false);
        await WriteOutputAsync(output, trailer, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Frames a PNG length/type and CRC using the existing reflected ISO3309 checksum polynomial.</summary>
    private static (byte[] Header, byte[] Trailer) FrameChunk(byte[] type, ReadOnlySpan<byte> data,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = new byte[8];
        BinaryPrimitives.WriteInt32BigEndian(header, data.Length);
        type.CopyTo(header, 4);
        var crc = UpdateCrc(uint.MaxValue, type, cancellationToken);
        crc = UpdateCrc(crc, data, cancellationToken);
        var trailer = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(trailer, ~crc);
        return (header, trailer);
    }

    /// <summary>Updates a table-driven CRC with bounded cancellation intervals and no payload copy.</summary>
    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes, CancellationToken cancellationToken)
    {
        for (var offset = 0; offset < bytes.Length; offset++)
        {
            if ((offset & (CancellationBlockBytes - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
            crc = CrcTable[(crc ^ bytes[offset]) & 255] ^ (crc >> 8);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return crc;
    }

    /// <summary>Builds the same PNG/ZIP CRC table already used by the portable BMT writer.</summary>
    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            var crc = index;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            table[index] = crc;
        }

        return table;
    }

    /// <summary>Segments one continuous zlib stream into bounded IDAT chunks, never owning the caller's stream.</summary>
    private sealed class IdatStream(Stream output, int chunkBytes, CancellationToken operationCancellationToken) : Stream
    {
        private readonly byte[] _buffer = new byte[chunkBytes];
        private int _count;
        private bool _aborted;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        /// <summary>Discards compressor finalization after failure; it does not touch or close borrowed output.</summary>
        internal void Abort() { _aborted = true; _count = 0; }

        /// <summary>Writes only the final retained compressed bytes after successful compressor finalization.</summary>
        internal async ValueTask CompleteAsync()
        {
            operationCancellationToken.ThrowIfCancellationRequested();
            if (_count == 0) return;
            await WriteChunkAsync(output, Idat, _buffer.AsMemory(0, _count), operationCancellationToken).ConfigureAwait(false);
            _count = 0;
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            while (!_aborted && !buffer.IsEmpty)
            {
                operationCancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(buffer.Length, _buffer.Length - _count);
                buffer[..count].CopyTo(_buffer.AsSpan(_count));
                _count += count;
                buffer = buffer[count..];
                if (_count != _buffer.Length) continue;
                WriteChunk(output, Idat, _buffer, operationCancellationToken);
                _count = 0;
            }
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            while (!_aborted && !buffer.IsEmpty)
            {
                operationCancellationToken.ThrowIfCancellationRequested();
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(buffer.Length, _buffer.Length - _count);
                buffer[..count].CopyTo(_buffer.AsMemory(_count));
                _count += count;
                buffer = buffer[count..];
                if (_count != _buffer.Length) continue;
                await WriteChunkAsync(output, Idat, _buffer, operationCancellationToken).ConfigureAwait(false);
                _count = 0;
            }
        }

        /// <summary>Supports a synchronous deflate fallback without blocking on an asynchronous continuation.</summary>
        private static void WriteChunk(Stream output, byte[] type, ReadOnlySpan<byte> data,
            CancellationToken cancellationToken)
        {
            var (header, trailer) = FrameChunk(type, data, cancellationToken);
            output.Write(header);
            cancellationToken.ThrowIfCancellationRequested();
            output.Write(data);
            cancellationToken.ThrowIfCancellationRequested();
            output.Write(trailer);
            cancellationToken.ThrowIfCancellationRequested();
        }

        public override void Flush() { /* IDAT boundaries are size/finalization boundaries, not zlib flushes. */ }
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { Abort(); base.Dispose(disposing); }
    }
}
