using System.Buffers.Binary;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Checks bit-exact raw Gray16 expansion independently of Windows conversion or GPU sampling.</summary>
public sealed class SceneGray16PixelsTests
{
    /// <summary>Every possible original sample remains exact in all RGB channels without introducing transparency.</summary>
    [Fact]
    public void EntireSampleRangeKeepsAllSixteenBits()
    {
        var samples = Enumerable.Range(0, 65536).Select(static value => (ushort)value).ToArray();
        var gray = GrayBytes(samples);
        var original = gray.ToArray();
        var png = Png(256, samples, null);
        var rgba = SceneGray16Pixels.Expand(gray, png, TestContext.Current.CancellationToken);

        Assert.Equal(samples.Length * 8, rgba.Length);
        for (var index = 0; index < samples.Length; index++)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                Assert.Equal(samples[index],
                    BinaryPrimitives.ReadUInt16LittleEndian(rgba.AsSpan(index * 8 + channel * 2, 2)));
            }

            Assert.Equal(ushort.MaxValue, BinaryPrimitives.ReadUInt16LittleEndian(rgba.AsSpan(index * 8 + 6, 2)));
        }

        Assert.Equal(original, gray);
    }

    /// <summary>Transparency compares the complete source sample, preserving zero and adjacent values with equal high bytes.</summary>
    /// <param name="marker">The original big-endian tRNS value, including a zero marker.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(32768)]
    [InlineData(32769)]
    [InlineData(65535)]
    public void TransparencyMatchesOnlyTheExactOriginalSample(ushort marker)
    {
        ushort[] samples = [0, 1, 32768, 32769, 65534, 65535];
        var png = Png(samples.Length, samples, marker);
        var rgba = SceneGray16Pixels.Expand(GrayBytes(samples), png, TestContext.Current.CancellationToken);

        for (var index = 0; index < samples.Length; index++)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                Assert.Equal(samples[index],
                    BinaryPrimitives.ReadUInt16LittleEndian(rgba.AsSpan(index * 8 + channel * 2, 2)));
            }

            var expectedAlpha = samples[index] == marker ? (ushort)0 : ushort.MaxValue;
            Assert.Equal(expectedAlpha, BinaryPrimitives.ReadUInt16LittleEndian(rgba.AsSpan(index * 8 + 6, 2)));
        }
    }

    /// <summary>Output is independent and retains the literal little-endian order of source low bits.</summary>
    [Fact]
    public void OutputOwnershipAndByteOrderRemainExplicit()
    {
        byte[] gray = [0x00, 0x80, 0x01, 0x80];
        var rgba = SceneGray16Pixels.Expand(gray, Png(2, [32768, 32769], null), TestContext.Current.CancellationToken);
        gray.AsSpan().Clear();
        Assert.Equal(new byte[] { 0, 128, 0, 128, 0, 128, 255, 255, 1, 128, 1, 128, 1, 128, 255, 255 }, rgba);
    }

    /// <summary>Dimension disagreement and incomplete native samples fail before an output buffer can be published.</summary>
    [Fact]
    public void MalformedGrayPayloadsAreRejected()
    {
        var png = Png(2, [32768, 32769], null);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.Expand([], png, token));
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.Expand(new byte[3], png, token));
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.Expand(new byte[2], png, token));
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.Expand(new byte[6], png, token));
        Assert.Throws<InvalidDataException>(() =>
            SceneGray16Pixels.Expand(new byte[4], ScenePngBuilder.Image(2, 1), token));
    }

    /// <summary>Chunk scans remain within the admitted byte extent even when callers violate the prior-admission contract.</summary>
    [Fact]
    public void TruncatedAndOversizedTransparencyChunksAreRejected()
    {
        var png = Png(1, [32768], 32768);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.Expand(new byte[2], png.AsSpan(0, 37), token));
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(33, 4), uint.MaxValue);
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.Expand(new byte[2], png, token));
    }

    /// <summary>
    ///     Byte-count admission rejects unrepresentable expansion without requiring a correspondingly huge input
    ///     allocation.
    /// </summary>
    [Fact]
    public void ExpandedByteCountIsPreflightedAgainstArrayLimit()
    {
        Assert.Equal(8, SceneGray16Pixels.GetExpandedByteCount(2));
        var largestWholeImage = Array.MaxLength / 8 * 2;
        Assert.Equal(largestWholeImage * 4, SceneGray16Pixels.GetExpandedByteCount(largestWholeImage));
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.GetExpandedByteCount(largestWholeImage + 2));
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.GetExpandedByteCount(int.MaxValue - 1));
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.GetExpandedByteCount(-2));
        Assert.Throws<InvalidDataException>(() => SceneGray16Pixels.GetExpandedByteCount(1));
    }

    /// <summary>Cancellation is observed before source validation or allocation and preserves the exact token.</summary>
    [Fact]
    public void PreCancellationPrecedesValidationAndAllocation()
    {
        var canceled = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => SceneGray16Pixels.Expand([], [], canceled));
        Assert.Equal(canceled, failure.CancellationToken);
    }

    /// <summary>Creates the native little-endian sample buffer independently of PNG byte ordering.</summary>
    /// <param name="samples">The original grayscale values.</param>
    /// <returns>Two little-endian bytes per sample.</returns>
    private static byte[] GrayBytes(ushort[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (var index = 0; index < samples.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(index * 2, 2), samples[index]);
        }

        return bytes;
    }

    /// <summary>Authors and strictly admits a grayscale16 fixture with optional exact transparency before testing expansion.</summary>
    /// <param name="width">The source width, dividing the supplied sample count.</param>
    /// <param name="samples">Complete top-left-origin sample rows.</param>
    /// <param name="transparent">Optional original sample rendered fully transparent.</param>
    /// <returns>An independently encoded PNG containing a harmless ancillary chunk before its optional tRNS marker.</returns>
    private static byte[] Png(int width, ushort[] samples, ushort? transparent)
    {
        var height = samples.Length / width;
        var rowBytes = width * 2 + 1;
        var filtered = new byte[height * rowBytes];
        for (var index = 0; index < samples.Length; index++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(filtered.AsSpan(index / width * rowBytes + 1 + index % width * 2, 2),
                samples[index]);
        }

        var output = new List<byte>(ScenePngBuilder.Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), height);
        header[8] = 16;
        ScenePngBuilder.Chunk(output, "IHDR", header);
        ScenePngBuilder.Chunk(output, "tEXt", "fixture\0Gray16 expansion"u8);
        if (transparent is { } marker)
        {
            Span<byte> value = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(value, marker);
            ScenePngBuilder.Chunk(output, "tRNS", value);
        }

        ScenePngBuilder.Chunk(output, "IDAT", ScenePngBuilder.Deflate(filtered));
        ScenePngBuilder.Chunk(output, "IEND", []);
        var result = output.ToArray();
        ScenePngAdmission.Validate(result, (long)samples.Length * 8, TestContext.Current.CancellationToken);
        return result;
    }
}
