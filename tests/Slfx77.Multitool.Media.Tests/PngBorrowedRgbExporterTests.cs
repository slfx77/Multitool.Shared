// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks borrowed RGB24 pixels and staged file publication against independent colors and PNG headers.</summary>
public sealed class PngBorrowedRgbExporterTests : IDisposable
{
    private readonly string _directory = Path.Combine(AppContext.BaseDirectory, "TestOutput",
        "png-borrowed-rgb-" + Guid.NewGuid().ToString("N"));

    private readonly ITestOutputHelper _output;

    /// <summary>Creates one uniquely owned fixture directory without preparing any output destination.</summary>
    /// <param name="output">Receives bounded encoded-size and elapsed observations.</param>
    public PngBorrowedRgbExporterTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_directory);
    }

    /// <summary>Removes only this fixture's unique direct child of the test-output directory.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "TestOutput")));
        if (!string.Equals(Path.GetDirectoryName(resolved), parent, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("png-borrowed-rgb-", StringComparison.Ordinal))
        {
            // A broken fixture path must fail cleanup rather than authorize recursive deletion elsewhere.
#pragma warning disable S3877 // Test-only disposal ownership guard deliberately reports an invalid cleanup target.
            throw new InvalidOperationException("The RGB fixture escaped its owned test-output directory.");
#pragma warning restore S3877
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Opaque colors retain row order and RGB24 encoding while trailing bytes and input ownership remain unchanged.</summary>
    [Fact]
    public async Task SavingPreservesOpaqueRowsAndBorrowedTrailingBytes()
    {
        byte[] pixels = [11, 22, 33, 44, 55, 66, 77, 88, 99, 101, 102, 103, 201, 202, 203];
        var original = pixels.ToArray();
        var path = Path.Combine(_directory, "nested", "colors.png");

        PngExporter.WritePngRgb(path, 2, 2, pixels);

        Assert.Equal(original, pixels);
        var png = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        Array.Clear(pixels);
        using var decoded = await Image.LoadAsync<Rgba32>(path, TestContext.Current.CancellationToken);
        Assert.Equal((2, 2), (decoded.Width, decoded.Height));
        Assert.Equal(new Rgba32(11, 22, 33, 255), decoded[0, 0]);
        Assert.Equal(new Rgba32(44, 55, 66, 255), decoded[1, 0]);
        Assert.Equal(new Rgba32(77, 88, 99, 255), decoded[0, 1]);
        Assert.Equal(new Rgba32(101, 102, 103, 255), decoded[1, 1]);
        Assert.True(png.AsSpan(12, 4).SequenceEqual("IHDR"u8));
        Assert.Equal((byte)8, png[24]);
        Assert.Equal((byte)2, png[25]); // PNG truecolor RGB has no alpha channel.
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory, "*", SearchOption.AllDirectories)));
    }

    /// <summary>Nonpositive dimensions fail before the staged writer can create an output parent.</summary>
    /// <param name="width">The supplied image width.</param>
    /// <param name="height">The supplied image height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void InvalidDimensionsDoNotCreateOutputParents(int width, int height)
    {
        var parent = Path.Combine(_directory, "uncreated");
        var path = Path.Combine(parent, "invalid.png");
        byte[] pixels = [1, 2, 3];
        var original = pixels.ToArray();

        Assert.ThrowsAny<ArgumentException>(() => PngExporter.WritePngRgb(path, width, height, pixels));

        Assert.Equal(original, pixels);
        Assert.False(Directory.Exists(parent));
    }

    /// <summary>A missing buffer, incomplete final pixel and overflowing extent all reject before filesystem work.</summary>
    [Fact]
    public void InvalidBuffersAndOverflowDoNotCreateOutputParents()
    {
        var parent = Path.Combine(_directory, "uncreated");
        var path = Path.Combine(parent, "invalid.png");
        byte[] pixels = [1, 2, 3, 4, 5];
        var original = pixels.ToArray();

        Assert.Throws<ArgumentNullException>(() => PngExporter.WritePngRgb(path, 1, 1, null!));
        Assert.ThrowsAny<ArgumentException>(() => PngExporter.WritePngRgb(path, 2, 1, pixels));
        Assert.Throws<OverflowException>(() => PngExporter.WritePngRgb(path, int.MaxValue, 2, pixels));

        Assert.Equal(original, pixels);
        Assert.False(Directory.Exists(parent));
    }

    /// <summary>Preflight rejection retains an existing output and leaves no temporary sibling behind.</summary>
    [Fact]
    public async Task RejectedPixelsPreserveExistingOutput()
    {
        var path = Path.Combine(_directory, "existing.png");
        byte[] previous = [91, 92, 93, 94];
        await File.WriteAllBytesAsync(path, previous, TestContext.Current.CancellationToken);
        byte[] pixels = [1, 2];

        Assert.ThrowsAny<ArgumentException>(() => PngExporter.WritePngRgb(path, 1, 1, pixels));

        Assert.Equal(previous, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory)));
    }

    /// <summary>A completed RGB PNG replaces an earlier file and leaves no staging payload beside it.</summary>
    [Fact]
    public async Task SuccessfulReplacementPublishesOnlyCompletedPng()
    {
        var path = Path.Combine(_directory, "existing.png");
        byte[] previous = [81, 82, 83];
        await File.WriteAllBytesAsync(path, previous, TestContext.Current.CancellationToken);
        byte[] pixels = [21, 43, 65, 201];
        var original = pixels.ToArray();

        PngExporter.WritePngRgb(path, 1, 1, pixels);

        Assert.Equal(original, pixels);
        using var decoded = await Image.LoadAsync<Rgba32>(path, TestContext.Current.CancellationToken);
        Assert.Equal(new Rgba32(21, 43, 65, 255), decoded[0, 0]);
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory)));
    }

    /// <summary>A conflicting destination directory rejects publication without changing its contents or earlier output.</summary>
    [Fact]
    public async Task PublicationFailurePreservesDestinationAndRemovesTemporary()
    {
        var completedPath = Path.Combine(_directory, "completed.png");
        PngExporter.WritePngRgb(completedPath, 1, 1, [7, 8, 9]);
        var completed = await File.ReadAllBytesAsync(completedPath, TestContext.Current.CancellationToken);
        var blockedPath = Path.Combine(_directory, "blocked.png");
        Directory.CreateDirectory(blockedPath);
        var sentinelPath = Path.Combine(blockedPath, "sentinel.bin");
        byte[] sentinel = [71, 72, 73, 74];
        await File.WriteAllBytesAsync(sentinelPath, sentinel, TestContext.Current.CancellationToken);
        byte[] pixels = [31, 32, 33];
        var original = pixels.ToArray();

        var failure = Record.Exception(() => PngExporter.WritePngRgb(blockedPath, 1, 1, pixels));

        Assert.NotNull(failure);
        Assert.True(failure is IOException or UnauthorizedAccessException,
            "A directory at the destination must reject publication of a PNG file.");
        Assert.Equal(original, pixels);
        Assert.True(Directory.Exists(blockedPath));
        Assert.Equal(sentinel, await File.ReadAllBytesAsync(sentinelPath, TestContext.Current.CancellationToken));
        Assert.Equal(completed, await File.ReadAllBytesAsync(completedPath, TestContext.Current.CancellationToken));
        string[] expectedFiles = [completedPath, sentinelPath];
        Assert.Equal(expectedFiles.Order(StringComparer.Ordinal),
            Directory.GetFiles(_directory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    /// <summary>Literal RGB Paeth bytes exercise stride three, first-row borders, both ties and an upper-left winner.</summary>
    /// <returns>Completion after default metadata, borrowed slices and independent byte readback agree.</returns>
    [Fact]
    public async Task ManagedRgbRetainsLiteralPaethStrideAndLegacyAncillary()
    {
        byte[] pixels = [2, 2, 9, 3, 0, 11, 5, 5, 7, 0, 3, 6, 10, 20, 30, 50, 60, 70];
        byte[] filtered = [4, 2, 2, 9, 1, 254, 2, 2, 5, 252, 4, 254, 1, 253, 10, 20, 21, 40, 40, 40];
        var storage = Enumerable.Repeat((byte)203, pixels.Length + 12).ToArray();
        pixels.CopyTo(storage, 5);
        var original = storage.ToArray();
        using var currentOutput = new MemoryStream();
        var token = TestContext.Current.CancellationToken;

        await RawPngEncoder.EncodeRgbAsync(3, 2, storage.AsMemory(5, pixels.Length), currentOutput, token);
        using var legacyOutput = new MemoryStream();
        using (var legacy = Image.WrapMemory<Rgb24>(storage.AsMemory(5, pixels.Length), 3, 2))
        {
            await legacy.SaveAsPngAsync(legacyOutput, token);
        }

        var actual = AssertRgbDefaultsAndPixels(legacyOutput.ToArray(), currentOutput.ToArray(), pixels);
        Assert.Equal(filtered, actual.Filtered);
        Assert.Equal(original, storage);
        Assert.True(currentOutput.CanWrite);
    }

    /// <summary>
    ///     Compact gradient, incompressible and wide-row cases compare old/new pixels and metadata, recording only small
    ///     metrics.
    /// </summary>
    /// <param name="pattern">Independent bounded RGB source pattern.</param>
    /// <param name="width">Positive width, including a row crossing the sixteen-KiB cancellation boundary.</param>
    /// <param name="height">Positive height.</param>
    /// <returns>Completion after exact readback and one paired size/time observation.</returns>
    [Theory]
    [InlineData("gradient", 257, 129)]
    [InlineData("noise", 701, 509)]
    [InlineData("wide", 5463, 4)]
    public async Task CompactRgbPatternsRetainDefaultsAndRecordSizeAndTime(string pattern, int width, int height)
    {
        var token = TestContext.Current.CancellationToken;
        var pixels = ComparisonRgbPixels(pattern, width, height);
        var original = pixels.ToArray();
        using var legacyOutput = new MemoryStream();
        var started = Stopwatch.GetTimestamp();
        using (var legacy = Image.WrapMemory<Rgb24>(pixels.AsMemory(), width, height))
        {
            await legacy.SaveAsPngAsync(legacyOutput, token);
        }

        var oldMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var legacyBytes = legacyOutput.ToArray();
        using var currentOutput = new MemoryStream();
        started = Stopwatch.GetTimestamp();
        await RawPngEncoder.EncodeRgbAsync(width, height, pixels, currentOutput, token);
        var newMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var currentBytes = currentOutput.ToArray();

        var actual = AssertRgbDefaultsAndPixels(legacyBytes, currentBytes, pixels);
        Assert.Equal((width, height), (actual.Width, actual.Height));
        if (pattern == "noise")
        {
            Assert.True(actual.IdatLengths.Length >= 2);
        }

        Assert.Equal(original, pixels);
        _output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"RGB_PNG_COMPARISON pattern={pattern} width={width} height={height} oldBytes={legacyBytes.Length} newBytes={currentBytes.Length} oldMilliseconds={oldMilliseconds:F3} newMilliseconds={newMilliseconds:F3}"));
    }

    /// <summary>Authors changing RGB samples independently of the encoder, with no media fixtures.</summary>
    private static byte[] ComparisonRgbPixels(string pattern, int width, int height)
    {
        var pixels = new byte[checked(width * height * 3)];
        if (pattern == "noise")
        {
            new Random(193).NextBytes(pixels);
            return pixels;
        }

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = (y * width + x) * 3;
                if (pattern == "gradient")
                {
                    pixels[offset] = (byte)(x * 255 / (width - 1));
                    pixels[offset + 1] = (byte)(y * 255 / (height - 1));
                    pixels[offset + 2] = (byte)((x + y) * 255 / (width + height - 2));
                }
                else
                {
                    Assert.Equal("wide", pattern);
                    pixels[offset] = unchecked((byte)(x + y * 3));
                    pixels[offset + 1] = unchecked((byte)((x >> 8) + y * 7));
                    pixels[offset + 2] = unchecked((byte)(((x * 3) >> 9) + y * 11));
                }
            }
        }

        return pixels;
    }

    /// <summary>Compares the exact former raw RGB route's ancillary chunks and decoded state against independent pixels.</summary>
    private static RgbReadback AssertRgbDefaultsAndPixels(byte[] legacy, byte[] current, byte[] pixels)
    {
        var expected = ReadRgbPng(legacy);
        var actual = ReadRgbPng(current);
        Assert.Equal(pixels, expected.Pixels);
        Assert.Equal(pixels, actual.Pixels);
        Assert.Equal("pHYs", Assert.Single(actual.Ancillary).Type);
        Assert.Equal(expected.Ancillary.Select(chunk => chunk.Type), actual.Ancillary.Select(chunk => chunk.Type));
        for (var index = 0; index < expected.Ancillary.Length; index++)
        {
            Assert.Equal(expected.Ancillary[index].Data, actual.Ancillary[index].Data);
        }

        using var oldImage = Image.Load<Rgb24>(legacy);
        using var newImage = Image.Load<Rgb24>(current);
        Assert.Equal(oldImage.Metadata.HorizontalResolution, newImage.Metadata.HorizontalResolution);
        Assert.Equal(oldImage.Metadata.VerticalResolution, newImage.Metadata.VerticalResolution);
        Assert.Equal(oldImage.Metadata.ResolutionUnits, newImage.Metadata.ResolutionUnits);
        Assert.Equal(oldImage.Metadata.GetPngMetadata().Gamma, newImage.Metadata.GetPngMetadata().Gamma);
        Assert.Equal(oldImage.Metadata.IccProfile?.ToByteArray(), newImage.Metadata.IccProfile?.ToByteArray());
        Assert.Equal(oldImage.Metadata.ExifProfile?.ToByteArray(), newImage.Metadata.ExifProfile?.ToByteArray());
        var decoded = new byte[pixels.Length];
        oldImage.CopyPixelDataTo(decoded);
        Assert.Equal(pixels, decoded);
        newImage.CopyPixelDataTo(decoded);
        Assert.Equal(pixels, decoded);
        return actual;
    }

    /// <summary>Independently checks RGB8 framing, bitwise CRC, exact zlib extent and Paeth reconstruction.</summary>
    private static RgbReadback ReadRgbPng(byte[] png)
    {
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png.AsSpan(0, 8).ToArray());
        using var compressed = new MemoryStream();
        var lengths = new List<int>();
        var ancillary = new List<AncillaryChunk>();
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
            Assert.Equal(BitwiseRgbCrc(png.AsSpan(offset + 4, length + 4)),
                BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length, 4)));
            switch (type)
            {
                case "IHDR":
                    Assert.Equal(8, offset);
                    Assert.Equal(13, length);
                    width = BinaryPrimitives.ReadInt32BigEndian(data);
                    height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                    Assert.Equal(new byte[] { 8, 2, 0, 0, 0 }, data[8..].ToArray());
                    break;
                case "IDAT":
                    Assert.True(width > 0 && height > 0 && !ended);
                    Assert.InRange(length, 1, 1048576);
                    compressed.Write(data);
                    lengths.Add(length);
                    break;
                case "IEND":
                    Assert.Equal(0, length);
                    Assert.Equal(png.Length, offset + 12);
                    ended = true;
                    break;
                default:
                    Assert.True((png[offset + 4] & 32) != 0);
                    ancillary.Add(new AncillaryChunk(type, data.ToArray()));
                    if (type == "pHYs")
                    {
                        Assert.Equal(new byte[] { 0, 0, 14, 196, 0, 0, 14, 196, 1 }, data.ToArray());
                    }

                    break;
            }

            offset += length + 12;
        }

        Assert.True(ended && width > 0 && height > 0 && lengths.Count > 0);
        var filtered = new byte[checked((width * 3 + 1) * height)];
        compressed.Position = 0;
        using (var inflater = new ZLibStream(compressed, CompressionMode.Decompress, true))
        {
            inflater.ReadExactly(filtered);
            Assert.Equal(-1, inflater.ReadByte());
        }

        return new RgbReadback(width, height, DecodeRgbPaeth(filtered, width, height), filtered,
            lengths.ToArray(), ancillary.ToArray());
    }

    /// <summary>Reconstructs byte-filtered RGB samples with stride three and independently expressed predictor distances.</summary>
    private static byte[] DecodeRgbPaeth(byte[] filtered, int width, int height)
    {
        var rowBytes = checked(width * 3);
        var pixels = new byte[checked(rowBytes * height)];
        for (var row = 0; row < height; row++)
        {
            var start = row * (rowBytes + 1);
            Assert.Equal(4, filtered[start]);
            for (var offset = 0; offset < rowBytes; offset++)
            {
                var left = offset < 3 ? 0 : pixels[row * rowBytes + offset - 3];
                var above = row == 0 ? 0 : pixels[(row - 1) * rowBytes + offset];
                var upperLeft = row == 0 || offset < 3 ? 0 : pixels[(row - 1) * rowBytes + offset - 3];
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

        return pixels;
    }

    /// <summary>Computes the PNG checksum bit by bit without the production table or chunk helpers.</summary>
    private static uint BitwiseRgbCrc(ReadOnlySpan<byte> bytes)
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

    /// <summary>One exact ancillary payload in its original order.</summary>
    private sealed record AncillaryChunk(string Type, byte[] Data);

    /// <summary>Independent RGB8 wire and pixel observations.</summary>
    private sealed record RgbReadback(
        int Width,
        int Height,
        byte[] Pixels,
        byte[] Filtered,
        int[] IdatLengths,
        AncillaryChunk[] Ancillary);
}
