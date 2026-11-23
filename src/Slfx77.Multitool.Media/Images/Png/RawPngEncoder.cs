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
    private static readonly byte[] Fdat = "fdAT"u8.ToArray();
    private static readonly byte[] Actl = "acTL"u8.ToArray();
    private static readonly byte[] Fctl = "fcTL"u8.ToArray();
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

    /// <summary>Writes complete owned canvases as one PNG/APNG without dropping animation, precision or admitted metadata.</summary>
    /// <param name="image">Independently owned straight-alpha full canvases and source metadata.</param>
    /// <param name="colorType">PNG gray, RGB, gray-alpha or RGBA; palettes have already been expanded.</param>
    /// <param name="bitDepth">Eight or sixteen output bits; eight-bit storage may be expanded exactly by 257.</param>
    /// <param name="destination">Borrowed writable output, never closed here.</param>
    /// <param name="cancellationToken">Cancellation during conversion, filtering, compression and writes.</param>
    /// <returns>Completion after IEND; a failure may leave partial output.</returns>
    /// <remarks>
    ///     Every animation frame is a full-canvas SOURCE replacement. Original delay fractions and play count
    ///     remain exact; full replacement preserves displayed frames independently of prior disposal, including
    ///     after root-only edits. A separate default image remains excluded from animation. Three row buffers,
    ///     bounded IDAT/fdAT staging and external zlib workspace are additional to the already owned canvases.
    /// </remarks>
    internal static async Task EncodeSequenceAsync(PngImageSequence image, int colorType, int bitDepth,
        Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The PNG destination must be writable.", nameof(destination));
        }

        if (colorType is not (0 or 2 or 4 or 6) || bitDepth is not (8 or 16))
        {
            throw new ArgumentOutOfRangeException(nameof(colorType),
                "Only direct eight/sixteen-bit PNG samples are admitted.");
        }

        if (image.Width <= 0 || image.Height <= 0 || image.Frames.Count == 0 || image.BitsPerSample is not (8 or 16) ||
            (!image.HasAnimation && image.Frames.Count != 1))
        {
            throw new ArgumentException("The complete PNG sequence has no valid canvas.", nameof(image));
        }

        var expected = checked(image.Width * image.Height * 4 * (image.BitsPerSample / 8));
        foreach (var frame in image.Frames)
        {
            if (frame.Pixels.Length != expected)
            {
                throw new ArgumentException("A frame does not cover the complete PNG canvas.", nameof(image));
            }
        }

        var animationFrames = image.Frames.Count - (image.AnimateRootFrame ? 0 : 1);
        if (image.HasAnimation && animationFrames == 0)
        {
            throw new ArgumentException("The animation has no animation frames.", nameof(image));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), image.Height);
        header[8] = checked((byte)bitDepth);
        header[9] = checked((byte)colorType);
        await WriteOutputAsync(destination, Signature, cancellationToken).ConfigureAwait(false);
        await WriteChunkAsync(destination, Ihdr, header, cancellationToken).ConfigureAwait(false);
        await PngTransformMetadata.WriteAsync(image, colorType, bitDepth, destination, false, cancellationToken)
            .ConfigureAwait(false);
        if (!image.Metadata.Any(chunk => chunk.Type == "pHYs"))
        {
            await WriteChunkAsync(destination, Phys, PhysicalDensity, cancellationToken).ConfigureAwait(false);
        }

        var sequence = new ChunkSequence();
        if (image.HasAnimation)
        {
            var control = new byte[8];
            BinaryPrimitives.WriteUInt32BigEndian(control, checked((uint)animationFrames));
            BinaryPrimitives.WriteUInt32BigEndian(control.AsSpan(4), image.RepeatCount);
            await WriteChunkAsync(destination, Actl, control, cancellationToken).ConfigureAwait(false);
        }

        for (var index = 0; index < image.Frames.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var frame = image.Frames[index];
            if (image.HasAnimation && (index != 0 || image.AnimateRootFrame))
            {
                var control = new byte[26];
                BinaryPrimitives.WriteUInt32BigEndian(control, sequence.Next());
                BinaryPrimitives.WriteInt32BigEndian(control.AsSpan(4), image.Width);
                BinaryPrimitives.WriteInt32BigEndian(control.AsSpan(8), image.Height);
                BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(20), frame.DelayNumerator);
                BinaryPrimitives.WriteUInt16BigEndian(control.AsSpan(22), frame.DelayDenominator);
                // Full SOURCE canvases carry complete displayed pixels. NONE leaves the final displayed frame
                // intact and avoids changing later canvases when only root pixels were edited after decoding.
                await WriteChunkAsync(destination, Fctl, control, cancellationToken).ConfigureAwait(false);
            }

            var channels = colorType switch { 0 => 1, 2 => 3, 4 => 2, _ => 4 };
            var bytesPerPixel = channels * (bitDepth / 8);
            var packed = new byte[checked(image.Width * bytesPerPixel)];
            await WriteImageDataAsync(image.Width, image.Height, frame.Pixels, bytesPerPixel, destination,
                index == 0 ? null : sequence, row =>
                {
                    PackCanvasRow(image, frame, row, colorType, bitDepth, packed, cancellationToken);
                    return packed;
                }, cancellationToken).ConfigureAwait(false);
        }

        await PngTransformMetadata.WriteAsync(image, colorType, bitDepth, destination, true, cancellationToken)
            .ConfigureAwait(false);
        await WriteChunkAsync(destination, Iend, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Converts one RGBA storage row to the chosen PNG channels/byte order without a complete image copy.</summary>
    private static void PackCanvasRow(PngImageSequence image, PngImageFrame frame, int row, int colorType,
        int bitDepth, byte[] packed, CancellationToken cancellationToken)
    {
        var sourceBytes = image.BitsPerSample / 8;
        var offset = checked(row * image.Width * 4 * sourceBytes);
        var target = 0;
        for (var x = 0; x < image.Width; x++)
        {
            if ((x & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            for (var channel = 0; channel < 4; channel++)
            {
                if ((colorType is 0 or 4 && channel is 1 or 2) || (channel == 3 && colorType is 0 or 2))
                {
                    continue;
                }

                var index = checked(offset + (x * 4 + channel) * sourceBytes);
                var sample = sourceBytes == 1
                    ? (ushort)(frame.Pixels[index] * 257)
                    : BinaryPrimitives.ReadUInt16LittleEndian(frame.Pixels.AsSpan(index, 2));
                if (bitDepth == 16)
                {
                    BinaryPrimitives.WriteUInt16BigEndian(packed.AsSpan(target, 2), sample);
                    target += 2;
                }
                else
                {
                    packed[target++] = checked((byte)((sample + 128) / 257));
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Uses the same Paeth/Optimal, default-density and borrowed-output policy for the three fixed raw layouts.</summary>
    private static async Task EncodeCoreAsync(int width, int height, ReadOnlyMemory<byte> pixels, int bytesPerPixel,
        Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The PNG destination must be writable.", nameof(destination));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = bytesPerPixel == 8 ? (byte)16 : (byte)8;
        header[9] = bytesPerPixel == 3 ? (byte)2 : (byte)6;
        await WriteOutputAsync(destination, Signature, cancellationToken).ConfigureAwait(false);
        await WriteChunkAsync(destination, Ihdr, header, cancellationToken).ConfigureAwait(false);
        await WriteChunkAsync(destination, Phys, PhysicalDensity, cancellationToken).ConfigureAwait(false);

        await WriteImageDataAsync(width, height, pixels, bytesPerPixel, destination, null, null, cancellationToken)
            .ConfigureAwait(false);
        await WriteChunkAsync(destination, Iend, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Compresses one borrowed canvas through the same bounded filter and IDAT/fdAT chunk writer.</summary>
    /// <param name="width">The positive canvas width.</param>
    /// <param name="height">The positive canvas height.</param>
    /// <param name="pixels">Stable complete straight-alpha samples.</param>
    /// <param name="bytesPerPixel">Three/eight-bit RGB, four/eight-bit RGBA or eight/sixteen-bit RGBA.</param>
    /// <param name="destination">The borrowed destination.</param>
    /// <param name="animationSequence">Null for IDAT; the shared checked animation counter for fdAT.</param>
    /// <param name="rowSource">Optional bounded row conversion; returned rows already have PNG byte order.</param>
    /// <param name="cancellationToken">Cancellation during filtering and writes.</param>
    private static async Task WriteImageDataAsync(int width, int height, ReadOnlyMemory<byte> pixels,
        int bytesPerPixel, Stream destination, ChunkSequence? animationSequence,
        Func<int, ReadOnlyMemory<byte>>? rowSource, CancellationToken cancellationToken)
    {
        var rowBytes = checked(width * bytesPerPixel);
        var previous = new byte[rowBytes];
        var filtered = new byte[checked(rowBytes + 1)];
        // Preserve a bounded chunk kernel without charging a complete MiB to every one-pixel normalization.
        var chunkBytes = Math.Clamp(pixels.Length, 1024, MaximumChunkBytes);
        using var chunks = new IdatStream(destination, chunkBytes, cancellationToken, animationSequence);
        ZLibStream? compressor = null;
        try
        {
            compressor = new ZLibStream(chunks, CompressionLevel.Optimal, true);
            for (var row = 0; row < height; row++)
            {
                var source = rowSource is null ? pixels.Slice(checked(row * rowBytes), rowBytes) : rowSource(row);
                if (rowSource is null && bytesPerPixel == 8)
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
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception primary)
        {
            // A compressor may emit a footer while disposing. After a primary failure all such output is
            // discarded; cleanup cannot write more bytes to the failed/canceled borrowed destination.
            chunks.Abort();
            if (compressor is not null)
            {
                try
                {
                    await compressor.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception cleanup)
                {
                    throw new AggregateException("PNG encoding and compressor cleanup failed.", primary, cleanup);
                }
            }

            throw;
        }
    }

    /// <summary>
    ///     Applies PNG Paeth with the declared three- or four-byte pixel stride, retaining the previous row until
    ///     filtering finishes.
    /// </summary>
    private static void PrepareRow(ReadOnlyMemory<byte> source, byte[] previous, byte[] filtered, int bytesPerPixel,
        CancellationToken cancellationToken)
    {
        var pixels = source.Span;
        filtered[0] = 4;
        for (var offset = 0; offset < pixels.Length; offset++)
        {
            if ((offset & (CancellationBlockBytes - 1)) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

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
        if (leftDistance <= aboveDistance && leftDistance <= upperLeftDistance)
        {
            return left;
        }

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
    internal static async ValueTask WriteChunkAsync(Stream output, byte[] type, ReadOnlyMemory<byte> data,
        CancellationToken cancellationToken)
    {
        var (header, trailer) = FrameChunk(type, data.Span, cancellationToken);
        await WriteOutputAsync(output, header, cancellationToken).ConfigureAwait(false);
        if (!data.IsEmpty)
        {
            await WriteOutputAsync(output, data, cancellationToken).ConfigureAwait(false);
        }

        await WriteOutputAsync(output, trailer, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Frames a bounded compressed fragment as IDAT or as fdAT with its checked sequence prefix.</summary>
    private static async ValueTask WriteDataChunkAsync(Stream destination, ReadOnlyMemory<byte> data,
        ChunkSequence? sequence, CancellationToken cancellationToken)
    {
        var framed = FrameData(sequence, data.Span, cancellationToken);
        await WriteChunkAsync(destination, sequence is null ? Idat : Fdat, framed is null ? data : framed,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Adds only the four-byte APNG sequence prefix; ordinary IDAT retains its existing borrowed buffer.</summary>
    private static byte[]? FrameData(ChunkSequence? sequence, ReadOnlySpan<byte> data,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (sequence is null)
        {
            return null;
        }

        var payload = new byte[checked(data.Length + 4)];
        BinaryPrimitives.WriteUInt32BigEndian(payload, sequence.Next());
        data.CopyTo(payload.AsSpan(4));
        return payload;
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
            if ((offset & (CancellationBlockBytes - 1)) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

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
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }

            table[index] = crc;
        }

        return table;
    }

    /// <summary>Owns only the checked fcTL/fdAT ordinal for one encoder invocation, with no external resource.</summary>
    private sealed class ChunkSequence
    {
        private ulong _value;

        /// <summary>Returns the next sequence number, rejecting an unrepresentable additional animation chunk.</summary>
        internal uint Next()
        {
            return checked((uint)_value++);
        }
    }

    /// <summary>Segments one continuous zlib stream into bounded IDAT chunks, never owning the caller's stream.</summary>
    private sealed class IdatStream(
        Stream output,
        int chunkBytes,
        CancellationToken operationCancellationToken,
        ChunkSequence? animationSequence = null) : Stream
    {
        private readonly byte[] _buffer = new byte[chunkBytes];
        private bool _aborted;
        private int _count;

        /// <summary>Reports that this compressed-chunk sink does not support reads.</summary>
        public override bool CanRead => false;

        /// <summary>Reports that PNG chunk output cannot be repositioned.</summary>
        public override bool CanSeek => false;

        /// <summary>Reports the write-only contract, including after abort when writes are discarded.</summary>
        public override bool CanWrite => true;

        /// <summary>Rejects length queries because this sink does not expose a seekable byte sequence.</summary>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        public override long Length => throw new NotSupportedException();

        /// <summary>Rejects both position queries and changes on the sequential chunk sink.</summary>
        /// <exception cref="NotSupportedException">Always thrown by either accessor.</exception>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Discards compressor finalization after failure; it does not touch or close borrowed output.</summary>
        internal void Abort()
        {
            _aborted = true;
            _count = 0;
        }

        /// <summary>Writes only the final retained compressed bytes after successful compressor finalization.</summary>
        internal async ValueTask CompleteAsync()
        {
            operationCancellationToken.ThrowIfCancellationRequested();
            if (_count == 0)
            {
                return;
            }

            await WriteDataChunkAsync(output, _buffer.AsMemory(0, _count), animationSequence,
                operationCancellationToken).ConfigureAwait(false);
            _count = 0;
        }

        /// <summary>Passes a borrowed array slice to the bounded synchronous chunk writer.</summary>
        /// <param name="buffer">Compressed bytes, borrowed until this call returns.</param>
        /// <param name="offset">Start of the requested slice.</param>
        /// <param name="count">Number of compressed bytes to consume.</param>
        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

        /// <summary>Buffers compressed bytes and writes each full chunk synchronously; aborted output is discarded.</summary>
        /// <param name="buffer">Borrowed compressed bytes copied only into the fixed chunk buffer.</param>
        /// <remarks>
        ///     Observes operation cancellation before each copy and between physical chunk writes. Partial output is possible
        ///     on failure.
        /// </remarks>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            while (!_aborted && !buffer.IsEmpty)
            {
                operationCancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(buffer.Length, _buffer.Length - _count);
                buffer[..count].CopyTo(_buffer.AsSpan(_count));
                _count += count;
                buffer = buffer[count..];
                if (_count != _buffer.Length)
                {
                    continue;
                }

                WriteDataChunk(output, _buffer, animationSequence, operationCancellationToken);
                _count = 0;
            }
        }

        /// <summary>Forwards a borrowed array slice to asynchronous bounded chunk output.</summary>
        /// <param name="buffer">Compressed bytes that must remain stable until completion.</param>
        /// <param name="offset">Start of the requested slice.</param>
        /// <param name="count">Number of compressed bytes to consume.</param>
        /// <param name="cancellationToken">Cancellation checked before each copy into the chunk buffer.</param>
        /// <returns>Completion after the slice is buffered or emitted, or discarded after abort.</returns>
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        /// <summary>Buffers compressed bytes and asynchronously emits full chunks without closing borrowed output.</summary>
        /// <param name="buffer">Compressed bytes that must remain stable until completion.</param>
        /// <param name="cancellationToken">
        ///     Checked with operation cancellation before each copy; physical output uses operation
        ///     cancellation.
        /// </param>
        /// <returns>Completion after all supplied bytes are buffered or emitted, or discarded after abort.</returns>
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            while (!_aborted && !buffer.IsEmpty)
            {
                operationCancellationToken.ThrowIfCancellationRequested();
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(buffer.Length, _buffer.Length - _count);
                buffer[..count].CopyTo(_buffer.AsMemory(_count));
                _count += count;
                buffer = buffer[count..];
                if (_count != _buffer.Length)
                {
                    continue;
                }

                await WriteDataChunkAsync(output, _buffer, animationSequence, operationCancellationToken)
                    .ConfigureAwait(false);
                _count = 0;
            }
        }

        /// <summary>Supports a synchronous deflate fallback without blocking on an asynchronous continuation.</summary>
        private static void WriteDataChunk(Stream output, ReadOnlySpan<byte> data, ChunkSequence? sequence,
            CancellationToken cancellationToken)
        {
            var framed = FrameData(sequence, data, cancellationToken);
            var payload = framed is null ? data : framed;
            var (header, trailer) = FrameChunk(sequence is null ? Idat : Fdat, payload, cancellationToken);
            output.Write(header);
            cancellationToken.ThrowIfCancellationRequested();
            output.Write(payload);
            cancellationToken.ThrowIfCancellationRequested();
            output.Write(trailer);
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>Leaves pending bytes buffered; chunk boundaries are determined by capacity and explicit completion.</summary>
        public override void Flush()
        {
            /* IDAT boundaries are size/finalization boundaries, not zlib flushes. */
        }

        /// <summary>Completes immediately without emitting a chunk or forwarding a flush.</summary>
        /// <param name="cancellationToken">Ignored because this operation performs no work.</param>
        /// <returns>An already completed task.</returns>
        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        /// <summary>Rejects reads from the write-only compressed-chunk sink.</summary>
        /// <param name="buffer">Unused destination.</param>
        /// <param name="offset">Unused destination offset.</param>
        /// <param name="count">Unused requested byte count.</param>
        /// <returns>No value; this operation always throws.</returns>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects repositioning of sequential PNG chunk output.</summary>
        /// <param name="offset">Unused seek offset.</param>
        /// <param name="origin">Unused seek origin.</param>
        /// <returns>No value; this operation always throws.</returns>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects resizing of the write-only compressed-chunk sink.</summary>
        /// <param name="value">Unused requested length.</param>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <summary>Aborts pending compressed bytes and disposes this wrapper while leaving borrowed output open.</summary>
        /// <param name="disposing">Forwarded to the base stream disposal implementation.</param>
        protected override void Dispose(bool disposing)
        {
            Abort();
            base.Dispose(disposing);
        }
    }
}
