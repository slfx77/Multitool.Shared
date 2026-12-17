// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks the managed raw-RGBA encoder through default-policy comparison, literal Paeth, bitwise CRC and row
///     readback.
/// </summary>
public sealed class Rgba8PngEncoderTests(ITestOutputHelper output)
{
    /// <summary>Top-left rows, exact alpha and colored transparent pixels survive both raw-pixel entry points.</summary>
    /// <param name="width">Positive odd or single-pixel width.</param>
    /// <param name="height">Positive odd or single-pixel height.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(7, 5)]
    [InlineData(33, 17)]
    public async Task BorrowedSlicesPreserveDefaultAncillaryPixelsAndTransparentRgb(int width, int height)
    {
        var pixels = LiteralPixels(width, height);
        var storage = Enumerable.Repeat((byte)203, pixels.Length + 22).ToArray();
        pixels.CopyTo(storage, 9);
        var original = storage.ToArray();
        var image = new DecodedImage(width, height, storage.AsMemory(9, pixels.Length));
        using var destination = new MemoryStream();

        await PngExporter.WriteAsync(image, destination, TestContext.Current.CancellationToken);

        Assert.True(destination.CanWrite);
        var actualBytes = destination.ToArray();
        // This is the exact pre-change raw-pixel entry path, not another call to the new encoder.
        using var referenceOutput = new MemoryStream();
        using (var referenceImage = Image.WrapMemory<Rgba32>(storage.AsMemory(9, pixels.Length), width, height))
        {
            await referenceImage.SaveAsPngAsync(referenceOutput, TestContext.Current.CancellationToken);
        }

        var referenceBytes = referenceOutput.ToArray();
        AssertDefaultMetadataAndPixels(referenceBytes, actualBytes, pixels);
        var readback = ReadPng(actualBytes);
        Assert.Equal((width, height), (readback.Width, readback.Height));
        Assert.Equal(pixels, readback.Pixels);
        Assert.Equal(new byte[] { 11, 22, 33, 0 }, readback.Pixels.AsSpan(0, 4).ToArray());
        Assert.Equal(pixels, ReadPng(PngExporter.Encode(image, TestContext.Current.CancellationToken)).Pixels);
        Assert.Equal(original, storage);
    }

    /// <summary>Repeated and near-repeated rows retain the correct Paeth neighbors across cancellation blocks.</summary>
    [Fact]
    public async Task RepeatedAndNearRepeatRowsRetainPaethNeighborsAcrossBlocks()
    {
        const int width = 8192;
        const int height = 4;
        var pixels = LiteralPixels(width, height);
        var rowBytes = width * 4;
        pixels.AsSpan(0, rowBytes).CopyTo(pixels.AsSpan(rowBytes, rowBytes));
        pixels.AsSpan(0, rowBytes).CopyTo(pixels.AsSpan(rowBytes * 2, rowBytes));
        pixels[rowBytes * 3 - 1] ^= 1;
        pixels.AsSpan(rowBytes * 2, rowBytes).CopyTo(pixels.AsSpan(rowBytes * 3, rowBytes));
        using var destination = new MemoryStream();

        await PngExporter.WriteAsync(new DecodedImage(width, height, pixels), destination,
            TestContext.Current.CancellationToken);

        var readback = ReadPng(destination.ToArray());
        Assert.Equal(new byte[] { 4, 4, 4, 4 }, readback.Filters);
        Assert.All(readback.Filtered.AsSpan(rowBytes + 2, rowBytes).ToArray(), value => Assert.Equal(0, value));
        Assert.NotEqual(0, readback.Filtered[(rowBytes + 1) * 3 - 1]);
        Assert.Equal(pixels, readback.Pixels);
    }

    /// <summary>Incompressible rows cross an IDAT boundary, with independently checked CRCs and no extra inflated bytes.</summary>
    [Fact]
    public async Task MultipleIdatChunksHaveIndependentCrcAndExactInflatedExtent()
    {
        const int side = 700;
        var pixels = Noise(side, side);
        using var destination = new MemoryStream();

        await PngExporter.WriteAsync(new DecodedImage(side, side, pixels), destination,
            TestContext.Current.CancellationToken);

        var readback = ReadPng(destination.ToArray());
        Assert.True(readback.IdatLengths.Length >= 2);
        Assert.All(readback.IdatLengths, length => Assert.InRange(length, 1, 1048576));
        Assert.Equal(pixels, readback.Pixels);
    }

    /// <summary>Failure in a live compressor's first IDAT leaves borrowed ownership intact and sends no cleanup footer.</summary>
    /// <param name="cancel">Whether the destination cancels the exact request instead of throwing the original I/O error.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterruptedAsyncOutputPreservesPrimaryAndDoesNotWriteDuringCleanup(bool cancel)
    {
        const int side = 700;
        var pixels = Noise(side, side);
        var original = pixels.ToArray();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var primary = new IOException("Original PNG destination failure.");
        // Signature + complete IHDR/pHYs + first IDAT frame + a partial compressed body: the compressor is still live.
        using var destination = new FailingDestination(8 + 25 + 21 + 8 + 100, cancel, cancellation, primary);
        var image = new DecodedImage(side, side, pixels);

        var failure = await Record.ExceptionAsync(() => PngExporter.WriteAsync(image, destination, cancellation.Token));

        if (cancel)
        {
            Assert.Equal(cancellation.Token,
                Assert.IsAssignableFrom<OperationCanceledException>(failure).CancellationToken);
        }
        else
        {
            Assert.Same(primary, failure);
        }

        Assert.True(destination.Failed);
        Assert.True(destination.CanWrite);
        Assert.False(destination.IsDisposed);
        Assert.Equal(0, destination.WritesAfterFailure);
        Assert.Equal(original, pixels);
    }

    /// <summary>
    ///     Literal filtered bytes distinguish first-row/left-edge handling, RGBA stride and both unequal-value Paeth
    ///     ties.
    /// </summary>
    [Fact]
    public async Task PaethUsesLiteralFirstRowLeftEdgesAndTieOrder()
    {
        byte[] pixels = [2, 2, 20, 9, 3, 0, 10, 11, 5, 5, 4, 7, 0, 3, 10, 6, 10, 20, 30, 40, 50, 60, 70, 80];
        byte[] filtered =
        [
            4, 2, 2, 20, 9, 1, 254, 246, 2, 2, 5, 250, 252,
            4, 254, 1, 246, 253, 10, 20, 20, 31, 40, 40, 40, 40
        ];
        using var destination = new MemoryStream();

        await PngExporter.WriteAsync(new DecodedImage(3, 2, pixels), destination,
            TestContext.Current.CancellationToken);

        var actual = ReadPng(destination.ToArray());
        Assert.Equal(filtered, actual.Filtered);
        Assert.Equal(pixels, actual.Pixels);
    }

    /// <summary>Records bounded old/new encoded sizes and elapsed observations while requiring exact pixels/default metadata.</summary>
    /// <param name="pattern">Independent synthetic source pattern.</param>
    /// <param name="width">Declared bounded width, including a changing row wider than 32 KiB.</param>
    /// <param name="height">Declared bounded height.</param>
    [Theory]
    [InlineData("gradient2d", 257, 129)]
    [InlineData("noise", 257, 129)]
    [InlineData("repeated", 513, 8)]
    [InlineData("transparent", 127, 65)]
    [InlineData("wide-changing", 8193, 4)]
    public async Task CompactPatternsPreserveDefaultsAndRecordEncodedSizeAndTime(string pattern, int width, int height)
    {
        var token = TestContext.Current.CancellationToken;
        var pixels = ComparisonPixels(pattern, width, height);
        var original = pixels.ToArray();
        using var legacyOutput = new MemoryStream();
        var started = Stopwatch.GetTimestamp();
        using (var legacy = Image.WrapMemory<Rgba32>(pixels.AsMemory(), width, height))
        {
            await legacy.SaveAsPngAsync(legacyOutput, token);
        }

        var legacyMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var legacyBytes = legacyOutput.ToArray();
        using var currentOutput = new MemoryStream();
        started = Stopwatch.GetTimestamp();
        await PngExporter.WriteAsync(new DecodedImage(width, height, pixels), currentOutput, token);
        var currentMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var currentBytes = currentOutput.ToArray();

        AssertDefaultMetadataAndPixels(legacyBytes, currentBytes, pixels);
        Assert.Equal(pixels, ReadPng(currentBytes).Pixels);
        Assert.Equal(original, pixels);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"PNG_COMPARISON pattern={pattern} width={width} height={height} oldBytes={legacyBytes.Length} newBytes={currentBytes.Length} oldMilliseconds={legacyMilliseconds:F3} newMilliseconds={currentMilliseconds:F3}"));
    }

    /// <summary>Compares exact generated ancillary payloads and independent ImageSharp interpretations of old and new PNGs.</summary>
    private static void AssertDefaultMetadataAndPixels(byte[] referenceBytes, byte[] actualBytes, byte[] pixels)
    {
        var referenceAncillary = ReadAncillaryChunks(referenceBytes);
        var actualAncillary = ReadAncillaryChunks(actualBytes);
        Assert.Equal(referenceAncillary.Select(chunk => chunk.Type), actualAncillary.Select(chunk => chunk.Type));
        for (var chunk = 0; chunk < referenceAncillary.Length; chunk++)
        {
            Assert.Equal(referenceAncillary[chunk].Data, actualAncillary[chunk].Data);
        }

        using var expectedDecoded = Image.Load<Rgba32>(referenceBytes);
        using var actualDecoded = Image.Load<Rgba32>(actualBytes);
        Assert.Equal(expectedDecoded.Metadata.HorizontalResolution, actualDecoded.Metadata.HorizontalResolution);
        Assert.Equal(expectedDecoded.Metadata.VerticalResolution, actualDecoded.Metadata.VerticalResolution);
        Assert.Equal(expectedDecoded.Metadata.ResolutionUnits, actualDecoded.Metadata.ResolutionUnits);
        Assert.Equal(expectedDecoded.Metadata.GetPngMetadata().Gamma, actualDecoded.Metadata.GetPngMetadata().Gamma);
        Assert.Equal(expectedDecoded.Metadata.IccProfile?.ToByteArray(),
            actualDecoded.Metadata.IccProfile?.ToByteArray());
        Assert.Equal(expectedDecoded.Metadata.ExifProfile?.ToByteArray(),
            actualDecoded.Metadata.ExifProfile?.ToByteArray());
        var referencePixels = new byte[pixels.Length];
        expectedDecoded.CopyPixelDataTo(referencePixels);
        Assert.Equal(pixels, referencePixels);
        var decodedPixels = new byte[pixels.Length];
        actualDecoded.CopyPixelDataTo(decodedPixels);
        Assert.Equal(referencePixels, decodedPixels);
    }

    /// <summary>Creates bounded source bytes independently of the PNG implementation, without media fixtures or file output.</summary>
    private static byte[] ComparisonPixels(string pattern, int width, int height)
    {
        if (pattern == "noise")
        {
            return Noise(width, height);
        }

        var pixels = new byte[checked(width * height * 4)];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width + x) * 4;
                switch (pattern)
                {
                    case "gradient2d":
                        pixels[index] = (byte)(x * 255 / (width - 1));
                        pixels[index + 1] = (byte)(y * 255 / (height - 1));
                        pixels[index + 2] = (byte)((x + y) * 255 / (width + height - 2));
                        pixels[index + 3] = 255;
                        break;
                    case "repeated":
                        pixels[index] = unchecked((byte)(x * 17));
                        pixels[index + 1] = unchecked((byte)(x * 31));
                        pixels[index + 2] = unchecked((byte)(x * 47));
                        pixels[index + 3] = 255;
                        break;
                    case "transparent":
                        pixels[index] = unchecked((byte)(11 + x * 17 + y));
                        pixels[index + 1] = unchecked((byte)(22 + x + y * 31));
                        pixels[index + 2] = unchecked((byte)(33 + x * 7 + y * 13));
                        pixels[index + 3] = (x + y) % 2 == 0 ? (byte)0 : (byte)127;
                        break;
                    case "wide-changing":
                        pixels[index] = unchecked((byte)(x + y * 3));
                        pixels[index + 1] = unchecked((byte)((x >> 8) + y * 7));
                        pixels[index + 2] = unchecked((byte)(((x * 3) >> 9) + y * 11));
                        pixels[index + 3] = 255;
                        break;
                    default:
                        throw new ArgumentException("Unknown synthetic PNG pattern.", nameof(pattern));
                }
            }
        }

        return pixels;
    }

    /// <summary>Independent expected RGBA bytes deliberately retain RGB under every fourth zero-alpha pixel.</summary>
    private static byte[] LiteralPixels(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        byte[] alpha = [0, 1, 127, 255];
        for (var pixel = 0; pixel < width * height; pixel++)
        {
            pixels[pixel * 4] = unchecked((byte)(11 + pixel * 17));
            pixels[pixel * 4 + 1] = unchecked((byte)(22 + pixel * 31));
            pixels[pixel * 4 + 2] = unchecked((byte)(33 + pixel * 47));
            pixels[pixel * 4 + 3] = alpha[pixel % alpha.Length];
        }

        return pixels;
    }

    /// <summary>Deterministic incompressible input, independently created without invoking any PNG writer.</summary>
    private static byte[] Noise(int width, int height)
    {
        var result = new byte[width * height * 4];
        new Random(71).NextBytes(result);
        return result;
    }

    /// <summary>Reads only the declared raw-RGBA PNG profile, with a bitwise CRC and exact bounded zlib readback.</summary>
    private static Readback ReadPng(byte[] png)
    {
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png.AsSpan(0, 8).ToArray());
        using var compressed = new MemoryStream();
        var lengths = new List<int>();
        var width = 0;
        var height = 0;
        var ended = false;
        for (var offset = 8; offset < png.Length;)
        {
            Assert.InRange(png.Length - offset, 12, int.MaxValue);
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
            Assert.InRange(length, 0, png.Length - offset - 12);
            var type = Encoding.ASCII.GetString(png, offset + 4, 4);
            var data = png.AsSpan(offset + 8, length);
            Assert.Equal(BitwiseCrc(png.AsSpan(offset + 4, length + 4)),
                BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length, 4)));
            if (type == "IHDR")
            {
                Assert.Equal(8, offset);
                Assert.Equal(13, length);
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                Assert.True(width > 0 && height > 0);
                Assert.Equal(new byte[] { 8, 6, 0, 0, 0 }, data[8..].ToArray());
            }
            else if (type == "pHYs")
            {
                Assert.Equal(33, offset);
                Assert.Equal(new byte[] { 0, 0, 14, 196, 0, 0, 14, 196, 1 }, data.ToArray());
            }
            else if (type == "IDAT")
            {
                Assert.True(width > 0 && height > 0 && !ended);
                Assert.InRange(length, 1, 1048576);
                compressed.Write(data);
                lengths.Add(length);
            }
            else
            {
                Assert.Equal("IEND", type);
                Assert.Equal(0, length);
                Assert.Equal(png.Length, offset + 12);
                ended = true;
            }

            offset += length + 12;
        }

        Assert.True(ended && lengths.Count > 0);
        var rowBytes = checked(width * 4);
        var filtered = new byte[checked((rowBytes + 1) * height)];
        compressed.Position = 0;
        using (var inflater = new ZLibStream(compressed, CompressionMode.Decompress, true))
        {
            inflater.ReadExactly(filtered);
            Assert.Equal(-1, inflater.ReadByte());
        }

        var pixels = new byte[checked(rowBytes * height)];
        var filters = new byte[height];
        for (var row = 0; row < height; row++)
        {
            var start = row * (rowBytes + 1);
            var filter = filters[row] = filtered[start];
            Assert.Equal(4, filter);
            for (var offset = 0; offset < rowBytes; offset++)
            {
                var left = offset < 4 ? 0 : pixels[row * rowBytes + offset - 4];
                var above = row == 0 ? 0 : pixels[(row - 1) * rowBytes + offset];
                var upperLeft = row == 0 || offset < 4 ? 0 : pixels[(row - 1) * rowBytes + offset - 4];
                // Equivalent PNG-spec distances, independently expressed from the encoder's estimate arithmetic.
                var distanceA = Math.Abs(above - upperLeft);
                var distanceB = Math.Abs(left - upperLeft);
                var distanceC = Math.Abs(left + above - 2 * upperLeft);
                var predictor = upperLeft;
                if (distanceA <= distanceB && distanceA <= distanceC)
                {
                    predictor = left;
                }
                else if (distanceB <= distanceC)
                {
                    predictor = above;
                }

                pixels[row * rowBytes + offset] = unchecked((byte)(filtered[start + 1 + offset] + predictor));
            }
        }

        return new Readback(width, height, pixels, filters, lengths.ToArray(), filtered);
    }

    /// <summary>Captures every ancillary payload from the legacy/default and new encoder, including unknown defaults.</summary>
    private static AncillaryChunk[] ReadAncillaryChunks(byte[] png)
    {
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png.AsSpan(0, 8).ToArray());
        var result = new List<AncillaryChunk>();
        for (var offset = 8; offset < png.Length;)
        {
            Assert.InRange(png.Length - offset, 12, int.MaxValue);
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
            Assert.InRange(length, 0, png.Length - offset - 12);
            Assert.Equal(BitwiseCrc(png.AsSpan(offset + 4, length + 4)),
                BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length, 4)));
            if ((png[offset + 4] & 32) != 0)
            {
                result.Add(new AncillaryChunk(Encoding.ASCII.GetString(png, offset + 4, 4),
                    png.AsSpan(offset + 8, length).ToArray()));
            }

            offset += length + 12;
        }

        return result.ToArray();
    }

    /// <summary>PNG CRC computed bit by bit, sharing no table or production framing helper.</summary>
    private static uint BitwiseCrc(ReadOnlySpan<byte> bytes)
    {
        var crc = uint.MaxValue;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xEDB88320u;
            }
        }

        return ~crc;
    }

    /// <summary>A PNG ancillary type and exact payload, independent of decoded metadata normalization.</summary>
    private sealed record AncillaryChunk(string Type, byte[] Data);

    /// <summary>Independently decoded fields and pixels used by the literal assertions.</summary>
    private sealed record Readback(
        int Width,
        int Height,
        byte[] Pixels,
        byte[] Filters,
        int[] IdatLengths,
        byte[] Filtered);

    /// <summary>Fails a physical async write at a specification-based byte offset and observes any forbidden later output.</summary>
    private sealed class FailingDestination(
        int byteLimit,
        bool cancel,
        CancellationTokenSource cancellation,
        IOException primary) : Stream
    {
        private readonly MemoryStream _storage = new();
        public bool Failed { get; private set; }
        public bool IsDisposed { get; private set; }
        public int WritesAfterFailure { get; private set; }

        /// <summary>Reports no read capability for this observed PNG destination.</summary>
        public override bool CanRead => false;

        /// <summary>Reports no seeking even though the accepted-byte cursor can be inspected.</summary>
        public override bool CanSeek => false;

        /// <summary>
        ///     Reports writable capability until disposal, including after the injected failure, to detect ownership changes
        ///     separately.
        /// </summary>
        public override bool CanWrite => !IsDisposed;

        /// <summary>Gets the accepted byte count from owned storage; disposed storage rejects the query.</summary>
        public override long Length => _storage.Length;

        /// <summary>Gets the owned storage cursor but rejects every assignment so output remains sequential.</summary>
        /// <exception cref="NotSupportedException">A caller attempts to assign the cursor.</exception>
        public override long Position
        {
            get => _storage.Position;
            set => throw new NotSupportedException();
        }

        /// <summary>Rejects synchronous array output to require the encoder's asynchronous write path.</summary>
        /// <param name="buffer">The unused source array.</param>
        /// <param name="offset">The unused source offset.</param>
        /// <param name="count">The unused source extent.</param>
        /// <exception cref="InvalidOperationException">No synchronous writes are accepted.</exception>
        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new InvalidOperationException("Expected asynchronous destination output.");
        }

        /// <summary>Rejects synchronous span output without accepting bytes.</summary>
        /// <param name="buffer">The unused borrowed source span.</param>
        /// <exception cref="InvalidOperationException">The test requires asynchronous destination output.</exception>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            throw new InvalidOperationException("Expected asynchronous destination output.");
        }

        /// <summary>Forwards the selected array memory to the same partial-write and injected-failure path used by memory callers.</summary>
        /// <param name="buffer">The borrowed source array, retained until completion.</param>
        /// <param name="offset">The first source byte.</param>
        /// <param name="count">The requested source extent.</param>
        /// <param name="cancellationToken">The write token passed unchanged to the memory overload.</param>
        /// <returns>The forwarded write task, preserving its cancellation or original I/O failure.</returns>
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        /// <summary>
        ///     Accepts only the prefix up to the byte limit, then cancels the captured source or throws the original I/O
        ///     exception.
        /// </summary>
        /// <param name="buffer">
        ///     Borrowed source memory kept valid until completion; a partial prefix may already be stored on
        ///     failure.
        /// </param>
        /// <param name="cancellationToken">
        ///     Checked before initial output and passed to storage writes; injected cancellation uses
        ///     the captured cancellation source.
        /// </param>
        /// <returns>Completion only while accepted storage remains below the failure limit.</returns>
        /// <remarks>
        ///     After failure, every further write increments WritesAfterFailure and throws before checking cancellation or
        ///     accepting bytes.
        /// </remarks>
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            if (Failed)
            {
                WritesAfterFailure++;
                throw new IOException("Cleanup attempted another physical PNG write.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            var accepted = Math.Min(buffer.Length, Math.Max(0, byteLimit - (int)_storage.Length));
            if (accepted != 0)
            {
                await _storage.WriteAsync(buffer[..accepted], cancellationToken).ConfigureAwait(false);
            }

            if (_storage.Length < byteLimit)
            {
                return;
            }

            Failed = true;
            if (cancel)
            {
                await cancellation.CancelAsync();
                throw new OperationCanceledException(cancellation.Token);
            }

            throw primary;
        }

        /// <summary>Rejects flushing to detect the encoder taking responsibility for borrowed output.</summary>
        /// <exception cref="InvalidOperationException">Every flush request is forbidden by this fixture.</exception>
        public override void Flush()
        {
            throw new InvalidOperationException("The encoder must not flush borrowed output.");
        }

        /// <summary>Rejects reading without inspecting or changing the destination array.</summary>
        /// <param name="buffer">The unused output array.</param>
        /// <param name="offset">The unused output offset.</param>
        /// <param name="count">The unused requested length.</param>
        /// <exception cref="NotSupportedException">The fixture is a write destination.</exception>
        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects every seek without changing accepted storage.</summary>
        /// <param name="offset">The unused requested displacement.</param>
        /// <param name="origin">The unused requested origin.</param>
        /// <exception cref="NotSupportedException">Output must remain sequential.</exception>
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects resizing without truncating or extending accepted output.</summary>
        /// <param name="value">The unused requested length.</param>
        /// <exception cref="NotSupportedException">The fixture cannot be resized.</exception>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <summary>Records disposal and releases owned storage only for explicit managed cleanup before delegating to Stream.</summary>
        /// <param name="disposing">Whether the internal memory stream is disposed; either value sets the observable flag.</param>
        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            if (disposing)
            {
                _storage.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
