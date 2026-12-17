using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Checks exact PNG16 words, borrowed ownership, malformed descriptions and cancellation boundaries.</summary>
public sealed class Rgba16PngExporterTests
{
    /// <summary>
    ///     Encoding preserves low bits, byte order, row order and nonzero color at zero alpha in a sliced borrowed
    ///     buffer.
    /// </summary>
    [Fact]
    public void EncodeRetainsExactWordsAndTransparentRgb()
    {
        ushort[] values =
        [
            0x1234, 0x5678, 0x9abc, 0, 0x8000, 0x4000, 0xffff, 0x8000,
            0x8001, 0x4001, 0xfffe, 0x8001, 1, 0x0100, 0xff00, 0xffff
        ];
        var pixels = new byte[3 + values.Length * 2 + 5];
        pixels.AsSpan().Fill(0xcd);
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(pixels.AsSpan(3 + index * 2), values[index]);
        }

        var original = pixels.ToArray();
        var borrowed = pixels.AsMemory(3, values.Length * 2);
        var image = new Rgba16Image(2, 2, borrowed);
        Assert.Equal(2, image.Width);
        Assert.Equal(2, image.Height);
        Assert.True(image.Pixels.Equals(borrowed));

        var encoded = PngExporter.Encode(image, TestContext.Current.CancellationToken);

        Assert.True(PngExporter.IsPng(encoded));
        Assert.Equal(16, encoded[24]);
        Assert.Equal(6, encoded[25]);
        using var result = Image.Load<Rgba64>(encoded);
        Assert.Equal(2, result.Width);
        Assert.Equal(2, result.Height);
        Assert.Equal(new Rgba64(0x1234, 0x5678, 0x9abc, 0), result[0, 0]);
        Assert.Equal(new Rgba64(0x8000, 0x4000, 0xffff, 0x8000), result[1, 0]);
        Assert.Equal(new Rgba64(0x8001, 0x4001, 0xfffe, 0x8001), result[0, 1]);
        Assert.Equal(new Rgba64(1, 0x0100, 0xff00, 0xffff), result[1, 1]);
        Assert.Equal(original, pixels);
    }

    /// <summary>Nonpositive dimensions cannot describe an image, independently of buffer length.</summary>
    /// <param name="width">Invalid or positive width.</param>
    /// <param name="height">Invalid or positive height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void RejectsNonpositiveDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Rgba16Image(width, height, new byte[8]));
    }

    /// <summary>The borrowed buffer must describe exactly one complete pixel without trailing or missing bytes.</summary>
    /// <param name="length">Invalid byte count for a one-pixel image.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(16)]
    public void RejectsMismatchedPixelLength(int length)
    {
        Assert.Throws<ArgumentException>(() => new Rgba16Image(1, 1, new byte[length]));
    }

    /// <summary>Large declared dimensions cannot wrap the payload count or appear to match an empty buffer.</summary>
    [Fact]
    public void RejectsUnrepresentableDimensionProducts()
    {
        Assert.Throws<ArgumentException>(() => new Rgba16Image(int.MaxValue, 1, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<OverflowException>(() => new Rgba16Image(int.MaxValue, int.MaxValue, ReadOnlyMemory<byte>.Empty));
    }

    /// <summary>The stream overload preserves exact samples and leaves both the destination and borrowed memory owner alive.</summary>
    /// <returns>Completion after independent sixteen-bit readback.</returns>
    [Fact]
    public async Task WriteAsyncPreservesDestinationAndSourceOwnership()
    {
        byte[] source = [0x34, 0x12, 0x78, 0x56, 0xbc, 0x9a, 0, 0];
        var original = source.ToArray();
        using var memory = new RgbaMipChainTestMemory(source);
        var image = new Rgba16Image(1, 1, memory.Memory);
        using var destination = new MemoryStream();

        await PngExporter.WriteAsync(image, destination, TestContext.Current.CancellationToken);

        Assert.True(destination.CanWrite);
        Assert.False(memory.IsDisposed);
        Assert.Equal(original, source);
        using var decoded = Image.Load<Rgba64>(destination.ToArray());
        Assert.Equal(new Rgba64(0x1234, 0x5678, 0x9abc, 0), decoded[0, 0]);
    }

    /// <summary>Invalid encoder arguments are rejected without reading any caller-owned samples.</summary>
    /// <returns>Completion after both public encoding entry points have rejected invalid arguments.</returns>
    [Fact]
    public async Task RejectsMissingImageOrUnwritableDestinationBeforeReadingPixels()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => PngExporter.Encode((Rgba16Image)null!, token));
        using var memory = new RgbaMipChainTestMemory(new byte[8]);
        var image = new Rgba16Image(1, 1, memory.Memory);
        var reads = memory.ReadCount;
        using var unwritable = new MemoryStream(new byte[8], false);
        await Assert.ThrowsAsync<ArgumentException>(() => PngExporter.WriteAsync(image, unwritable, token));
        await Assert.ThrowsAsync<ArgumentNullException>(() => PngExporter.WriteAsync(image, null!, token));
        using var writable = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            PngExporter.WriteAsync((Rgba16Image)null!, writable, token));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
        Assert.True(writable.CanWrite);
        Assert.Equal(0, writable.Length);
    }

    /// <summary>Cancellation before encoding prevents pixel reads and destination writes without releasing caller resources.</summary>
    /// <returns>Completion after synchronous and stream entry points report cancellation.</returns>
    [Fact]
    public async Task PreCancellationDoesNotReadOrDisposeBorrowedPixels()
    {
        using var memory = new RgbaMipChainTestMemory(new byte[8]);
        var image = new Rgba16Image(1, 1, memory.Memory);
        var reads = memory.ReadCount;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        using var destination = new MemoryStream();
        Assert.ThrowsAny<OperationCanceledException>(() => PngExporter.Encode(image, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PngExporter.WriteAsync(image, destination, cancellation.Token));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
        Assert.True(destination.CanWrite);
        Assert.Equal(0, destination.Length);
    }

    /// <summary>
    ///     Cancellation during real encoder writes retains source ownership and leaves only the documented partial
    ///     destination.
    /// </summary>
    /// <returns>Completion after cancellation propagates from an actual physical write.</returns>
    [Fact]
    public async Task CancellationDuringWritingPreservesCallerOwnership()
    {
        byte[] source = [0x34, 0x12, 0x78, 0x56, 0xbc, 0x9a, 1, 0x80];
        var original = source.ToArray();
        using var memory = new RgbaMipChainTestMemory(source);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var destination = new PngCancelAfterWriteStream(cancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PngExporter.WriteAsync(new Rgba16Image(1, 1, memory.Memory), destination, cancellation.Token));
        Assert.True(destination.CanWrite);
        Assert.True(destination.Length > 0);
        Assert.False(memory.IsDisposed);
        Assert.Equal(original, source);
    }

    /// <summary>
    ///     Source access failures and cancellation during the sample copy cannot escape as a completed PNG or dispose the
    ///     source.
    /// </summary>
    /// <param name="cancel">Whether the borrowed memory access cancels rather than throwing its own exception.</param>
    /// <returns>Completion after the original failure is observed.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PixelReadFailureLeavesDestinationAndOwnerIntact(bool cancel)
    {
        using var memory = new RgbaMipChainTestMemory(new byte[8]);
        var image = new Rgba16Image(1, 1, memory.Memory);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var destination = new MemoryStream();
        var failure = new InvalidOperationException("Synthetic borrowed RGBA16 read failure.");
        memory.WhenRead = () =>
        {
            if (!cancel)
            {
                throw failure;
            }

            cancellation.Cancel();
        };
        if (cancel)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                PngExporter.WriteAsync(image, destination, cancellation.Token));
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
                PngExporter.WriteAsync(image, destination, cancellation.Token)));
        }

        Assert.False(memory.IsDisposed);
        Assert.True(destination.CanWrite);
        Assert.Equal(0, destination.Length);
    }

    /// <summary>
    ///     Ordinary array slices preserve exact words, PNG byte order, Paeth edges and the former encoder's default
    ///     state.
    /// </summary>
    /// <param name="width">Two literal pixels or a wide row crossing the bounded filtering and copy intervals.</param>
    /// <returns>Completion after independent PNG16 and old-encoder comparisons.</returns>
    [Theory]
    [InlineData(2)]
    [InlineData(2051)]
    public async Task OrdinaryArraySlicesRetainWordsPaethAndLegacyDefaults(int width)
    {
        const int height = 2;
        ushort[] values;
        if (width == 2)
        {
            values =
            [
                0x0202, 0x0902, 0x1234, 0, 0x0300, 0x0b00, 0x8001, 0x8001,
                0x0003, 0x0603, 0x1235, 0, 0x0a14, 0x1e28, 0x8002, 0xffff
            ];
        }
        else
        {
            values = new ushort[checked(width * height * 4)];
            for (var index = 0; index < values.Length; index++)
            {
                values[index] = unchecked((ushort)(index * 257 + 0x1234));
                if ((index & 3) == 3 && index / 4 % 7 == 0)
                {
                    values[index] = 0;
                }
            }
        }

        var storage = Enumerable.Repeat((byte)203, checked(values.Length * 2 + 12)).ToArray();
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(storage.AsSpan(5 + index * 2), values[index]);
        }

        var original = storage.ToArray();
        var image = new Rgba16Image(width, height, storage.AsMemory(5, values.Length * 2));
        var token = TestContext.Current.CancellationToken;
        using var output = new MemoryStream();
        await PngExporter.WriteAsync(image, output, token);

        // Reproduce the former public route independently from literal channel words, not the new byte transform.
        var configuration = Configuration.Default.Clone();
        configuration.MaxDegreeOfParallelism = 1;
        using var legacyImage = new Image<Rgba64>(configuration, width, height);
        legacyImage.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < width; x++)
                {
                    var index = (y * width + x) * 4;
                    row[x] = new Rgba64(values[index], values[index + 1], values[index + 2], values[index + 3]);
                }
            }
        });
        using var legacyOutput = new MemoryStream();
        await legacyImage.SaveAsPngAsync(legacyOutput, new PngEncoder
        {
            ColorType = PngColorType.RgbWithAlpha,
            BitDepth = PngBitDepth.Bit16,
            TransparentColorMode = PngTransparentColorMode.Preserve
        }, token);

        var encoded = output.ToArray();
        var legacy = ReadPng16(legacyOutput.ToArray(), width, height);
        var actual = ReadPng16(encoded, width, height);
        Assert.Equal(legacy.Ancillary.Select(chunk => chunk.Type), actual.Ancillary.Select(chunk => chunk.Type));
        for (var index = 0; index < legacy.Ancillary.Length; index++)
        {
            Assert.Equal(legacy.Ancillary[index].Data, actual.Ancillary[index].Data);
        }

        var density = Assert.Single(actual.Ancillary);
        Assert.Equal("pHYs", density.Type);
        byte[] expectedDensity = [0, 0, 14, 196, 0, 0, 14, 196, 1];
        Assert.Equal(expectedDensity, density.Data);
        if (width == 2)
        {
            byte[] filtered =
            [
                4, 2, 2, 9, 2, 18, 52, 0, 0, 1, 254, 2, 254, 110, 205, 128, 1,
                4, 254, 1, 253, 1, 0, 1, 0, 0, 10, 20, 21, 40, 0, 1, 127, 254
            ];
            Assert.Equal(filtered, actual.Filtered);
        }

        using var decoded = Image.Load<Rgba64>(encoded);
        using var legacyDecoded = Image.Load<Rgba64>(legacyOutput.ToArray());
        Assert.Equal(width, decoded.Width);
        Assert.Equal(height, decoded.Height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width + x) * 4;
                Assert.Equal(new Rgba64(values[index], values[index + 1], values[index + 2], values[index + 3]),
                    decoded[x, y]);
            }
        }

        Assert.Equal(legacyDecoded.Metadata.HorizontalResolution, decoded.Metadata.HorizontalResolution);
        Assert.Equal(legacyDecoded.Metadata.VerticalResolution, decoded.Metadata.VerticalResolution);
        Assert.Equal(legacyDecoded.Metadata.ResolutionUnits, decoded.Metadata.ResolutionUnits);
        Assert.Equal(legacyDecoded.Metadata.GetPngMetadata().Gamma, decoded.Metadata.GetPngMetadata().Gamma);
        Assert.Equal(legacyDecoded.Metadata.IccProfile?.ToByteArray(), decoded.Metadata.IccProfile?.ToByteArray());
        Assert.Equal(legacyDecoded.Metadata.ExifProfile?.ToByteArray(), decoded.Metadata.ExifProfile?.ToByteArray());
        Assert.Equal(original, storage);
        Assert.True(output.CanWrite);
    }

    /// <summary>Every manager retains the complete source-copy gate, even when it can expose its backing array.</summary>
    /// <param name="exposeArray">Whether the manager explicitly supports array projection.</param>
    /// <param name="cancel">Whether the second source-row access cancels instead of throwing the original fault.</param>
    /// <returns>Completion after the exact failure and an untouched output/owner are observed.</returns>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SecondRowManagerFailurePreservesEmptyDestinationAndExactFailure(bool exposeArray, bool cancel)
    {
        byte[] source =
        [
            0x34, 0x12, 0x78, 0x56, 0xbc, 0x9a, 0, 0,
            0x35, 0x12, 0x79, 0x56, 0xbd, 0x9a, 1, 0x80
        ];
        var original = source.ToArray();
        using var memory = new LateReadMemory(source, exposeArray);
        var image = new Rgba16Image(1, 2, memory.Memory);
        Assert.Equal(exposeArray, MemoryMarshal.TryGetArray(image.Pixels, out var projected));
        if (exposeArray)
        {
            Assert.Same(source, projected.Array);
        }

        var projections = memory.ArrayProjectionCount;
        var reads = memory.ReadCount;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new InvalidOperationException("Synthetic second-row RGBA16 read failure.");
        memory.FailAtRead = reads + 2;
        memory.Failure = failure;
        if (cancel)
        {
            memory.CancelOnFailure = cancellation;
        }

        using var destination = new MemoryStream();
        if (cancel)
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                PngExporter.WriteAsync(image, destination, cancellation.Token));
            Assert.Equal(cancellation.Token, error.CancellationToken);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
                PngExporter.WriteAsync(image, destination, cancellation.Token)));
        }

        Assert.Equal(reads + 2, memory.ReadCount);
        Assert.Equal(projections, memory.ArrayProjectionCount);
        Assert.Equal(0, memory.PinCount);
        Assert.False(memory.IsDisposed);
        Assert.True(destination.CanWrite);
        Assert.Equal(0, destination.Length);
        Assert.Equal(original, source);
    }

    /// <summary>Reads actual PNG16 framing and filtered bytes without sharing the production word-swap or Paeth logic.</summary>
    private static Png16Readback ReadPng16(byte[] png, int width, int height)
    {
        Assert.True(PngExporter.IsPng(png));
        using var compressed = new MemoryStream();
        var ancillary = new List<(string Type, byte[] Data)>();
        var ended = false;
        for (var offset = 8; offset < png.Length;)
        {
            Assert.InRange(png.Length - offset, 12, int.MaxValue);
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
            Assert.InRange(length, 0, png.Length - offset - 12);
            var type = Encoding.ASCII.GetString(png, offset + 4, 4);
            var data = png.AsSpan(offset + 8, length);
            switch (type)
            {
                case "IHDR":
                    Assert.Equal(8, offset);
                    Assert.Equal(13, length);
                    Assert.Equal(width, BinaryPrimitives.ReadInt32BigEndian(data));
                    Assert.Equal(height, BinaryPrimitives.ReadInt32BigEndian(data[4..]));
                    Assert.Equal((byte)16, data[8]);
                    Assert.Equal((byte)6, data[9]);
                    Assert.Equal((byte)0, data[10]);
                    Assert.Equal((byte)0, data[11]);
                    Assert.Equal((byte)0, data[12]);
                    break;
                case "IDAT":
                    Assert.InRange(length, 1, 1048576);
                    compressed.Write(data);
                    break;
                case "IEND":
                    Assert.Equal(0, length);
                    Assert.Equal(png.Length, offset + 12);
                    ended = true;
                    break;
                default:
                    Assert.True((png[offset + 4] & 32) != 0);
                    ancillary.Add((type, data.ToArray()));
                    break;
            }

            offset += length + 12;
        }

        Assert.True(ended);
        var filtered = new byte[checked((width * 8 + 1) * height)];
        compressed.Position = 0;
        using var inflater = new ZLibStream(compressed, CompressionMode.Decompress, true);
        inflater.ReadExactly(filtered);
        Assert.Equal(-1, inflater.ReadByte());
        return new Png16Readback(filtered, ancillary.ToArray());
    }

    /// <summary>Retains only bounded fixture framing observations.</summary>
    private sealed record Png16Readback(byte[] Filtered, (string Type, byte[] Data)[] Ancillary);

    /// <summary>Provides an explicit array projection while independently faulting a later actual span read.</summary>
    /// <param name="pixels">The small caller-owned fixture.</param>
    /// <param name="exposeArray">Whether TryGetArray is supported.</param>
    private sealed class LateReadMemory(byte[] pixels, bool exposeArray) : MemoryManager<byte>
    {
        internal int ReadCount { get; private set; }
        internal int ArrayProjectionCount { get; private set; }
        internal int PinCount { get; private set; }
        internal int FailAtRead { get; set; }
        internal Exception? Failure { get; set; }
        internal CancellationTokenSource? CancelOnFailure { get; set; }
        internal bool IsDisposed { get; private set; }

        /// <summary>
        ///     Counts live span access and either returns the borrowed pixels, cancels at the configured access, or throws
        ///     the injected failure.
        /// </summary>
        /// <returns>
        ///     The same writable pixel span after any successful cancellation callback; the exporter must observe that
        ///     cancellation.
        /// </returns>
        /// <remarks>
        ///     Disposed access is rejected before counting. At the selected failure access, a missing exception produces the
        ///     fixture's own diagnostic.
        /// </remarks>
        public override Span<byte> GetSpan()
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            ReadCount++;
            if (ReadCount == FailAtRead)
            {
                if (CancelOnFailure is not null)
                {
                    CancelOnFailure.Cancel();
                }
                else
                {
                    throw Failure ??
                          new InvalidOperationException("The fixture did not supply its expected read fault.");
                }
            }

            return pixels;
        }

        /// <summary>Counts array projections and conditionally exposes the complete borrowed pixel array without copying.</summary>
        /// <param name="segment">The original array segment when enabled, otherwise the default empty segment.</param>
        /// <returns>The captured exposeArray setting; this fixture does not perform a disposal check here.</returns>
        protected override bool TryGetArray(out ArraySegment<byte> segment)
        {
            ArrayProjectionCount++;
            segment = exposeArray ? new ArraySegment<byte>(pixels) : default;
            return exposeArray;
        }

        /// <summary>Counts every pin attempt and rejects native pinning without exposing a pointer.</summary>
        /// <param name="elementIndex">The unused requested element index.</param>
        /// <exception cref="NotSupportedException">The fixture never creates native pins.</exception>
        public override MemoryHandle Pin(int elementIndex = 0)
        {
            PinCount++;
            throw new NotSupportedException("This fixture never provides native pins.");
        }

        /// <summary>Does nothing because every pin request is rejected before creating a native pin.</summary>
        public override void Unpin()
        {
            // Pin rejects all requests.
        }

        /// <summary>Marks the manager disposed without clearing or releasing the caller-owned pixel array.</summary>
        /// <param name="disposing">Unused; either disposal path sets the observable flag.</param>
        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
        }
    }
}
