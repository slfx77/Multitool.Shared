using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks exact sixteen-bit authored DDS storage, mixed-depth promotion and readback without generating mip
///     levels.
/// </summary>
public sealed class Rgba16DdsMipChainTests
{
    /// <summary>
    ///     Every legal sixteen-bit PNG layout retains its sample channels and hidden RGB under straight-alpha DDS
    ///     storage.
    /// </summary>
    /// <param name="color">The original PNG color organization.</param>
    /// <param name="transparency">Whether grayscale/RGB uses tRNS.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(4, false)]
    [InlineData(6, false)]
    public void SourceLayoutsRetainExactIntegerChannels(int color, bool transparency)
    {
        ushort[] samples = color switch
        {
            0 => [0x1200, 0x1201],
            2 => [0x1200, 0x3401, 0x8000, 0x1201, 0x3401, 0x8000],
            4 => [0x1200, 0, 0x1201, 0x8001],
            _ => [0x1200, 0x3401, 0x8000, 0, 0x1201, 0x3401, 0x8000, 0x8001]
        };
        ushort[]? marker = transparency ? color == 0 ? [0x1200] : [0x1200, 0x3401, 0x8000] : null;
        var source = new SceneImage("precision", Rgba16DdsFixture.Png(2, 1, color, 16, samples, marker));
        var dds = RgbaDdsMipChain.Encode(source, static _ => { }, TestContext.Current.CancellationToken);
        var firstAlpha = transparency || color is 4 or 6 ? (ushort)0 : ushort.MaxValue;
        var secondAlpha = color is 4 or 6 ? (ushort)0x8001 : ushort.MaxValue;
        ushort[] expected = color is 0 or 4
            ? [0x1200, 0x1200, 0x1200, firstAlpha, 0x1201, 0x1201, 0x1201, secondAlpha]
            : [0x1200, 0x3401, 0x8000, firstAlpha, 0x1201, 0x3401, 0x8000, secondAlpha];
        Assert.Equal(Rgba16DdsFixture.Dds(2, 1, expected), dds);
    }

    /// <summary>All grayscale source values remain distinct in every RGB lane, including the exact transparent marker.</summary>
    [Fact]
    public void AllSixteenBitValuesRetainLowBitsAndTransparentColor()
    {
        var samples = Enumerable.Range(0, 65536).Select(static value => (ushort)value).ToArray();
        var source = new SceneImage("all samples", Rgba16DdsFixture.Png(256, 256, 0, 16, samples, [32768]));
        var dds = RgbaDdsMipChain.Encode(source, static _ => { }, TestContext.Current.CancellationToken);
        Assert.Equal(148 + samples.Length * 8, dds.Length);
        for (var index = 0; index < samples.Length; index++)
        {
            var pixel = dds.AsSpan(148 + index * 8, 8);
            for (var channel = 0; channel < 3; channel++)
            {
                Assert.Equal(samples[index], BinaryPrimitives.ReadUInt16LittleEndian(pixel.Slice(channel * 2, 2)));
            }

            Assert.Equal(index == 32768 ? (ushort)0 : ushort.MaxValue,
                BinaryPrimitives.ReadUInt16LittleEndian(pixel[6..]));
        }
    }

    /// <summary>A sixteen-bit tail or base promotes the complete partial chain while expanding each eight-bit sample exactly.</summary>
    /// <param name="wideBase">Whether sixteen-bit data occurs in the base rather than the authored lower level.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedDepthChainsPromoteWithoutInventingMissingLevels(bool wideBase)
    {
        ushort[] narrow = [0x12, 0x80, 0xff, 0];
        ushort[] wide = [0x1200, 0x8001, 0xfffe, 1];
        var top = Repeat(wideBase ? wide : narrow, 8);
        var lower = Repeat(wideBase ? narrow : wide, 2);
        var source = new SceneImage("mixed", Rgba16DdsFixture.Png(4, 2, 6, wideBase ? 16 : 8, top),
            mipLevels: [new SceneImageMipLevel(2, 1, Rgba16DdsFixture.Png(2, 1, 6, wideBase ? 8 : 16, lower))]);
        var dds = RgbaDdsMipChain.Encode(source, static _ => { }, TestContext.Current.CancellationToken);
        var expectedTop = wideBase ? top : top.Select(static value => (ushort)(value * 257)).ToArray();
        var expectedLower = wideBase ? lower.Select(static value => (ushort)(value * 257)).ToArray() : lower;
        Assert.Equal(Rgba16DdsFixture.Dds(4, 2, expectedTop, expectedLower), dds);
        var restored =
            RgbaDdsMipChain.Decode(dds, "mixed", null, 8, static _ => { }, TestContext.Current.CancellationToken);
        AssertPixels(restored.CopyContent(), 4, 2, expectedTop);
        var mip = Assert.Single(restored.MipLevels);
        Assert.Equal((2, 1), (mip.Width, mip.Height));
        AssertPixels(mip.CopyContent(), 2, 1, expectedLower);
    }

    /// <summary>
    ///     Independent DX10 bytes become owned sixteen-bit PNG levels with source metadata and partial-chain boundaries
    ///     intact.
    /// </summary>
    [Fact]
    public void IndependentDx10ReadbackPreservesChannelsMetadataAndOwnership()
    {
        var top = Repeat([0, 1, 32768, 0], 8);
        var lower = Repeat([65535, 65534, 32769, 12345], 2);
        var bytes = Rgba16DdsFixture.Dds(4, 2, top, lower);
        var image = RgbaDdsMipChain.Decode(bytes, "original", "{\"source\":16}", 8,
            static _ => { }, TestContext.Current.CancellationToken);
        bytes.AsSpan().Clear();
        Assert.Equal("original", image.Name);
        Assert.Equal("{\"source\":16}", image.ExtrasJson);
        AssertPixels(image.CopyContent(), 4, 2, top);
        AssertPixels(Assert.Single(image.MipLevels).CopyContent(), 2, 1, lower);
    }

    /// <summary>The exact conservative encode and decode reservations admit the chain; one missing byte is rejected.</summary>
    [Fact]
    public void ExactBudgetsAccountForEightBytesPerPixel()
    {
        var top = Repeat([0x1200, 0x1201, 0xffff, 0], 4);
        ushort[] lower = [0x3400, 0x3401, 0, 0xffff];
        var source = new SceneImage("budget", Rgba16DdsFixture.Png(2, 2, 6, 16, top),
            mipLevels: [new SceneImageMipLevel(1, 1, Rgba16DdsFixture.Png(1, 1, 6, 16, lower))]);
        var encodedBytes = source.ByteLength + source.MipLevels[0].ByteLength;
        var encodeBudget = encodedBytes * 3L + 40 * 8 + 2 * 65536 + 148;
        var token = TestContext.Current.CancellationToken;
        var dds = RgbaDdsMipChain.Encode(source, new GlbImportBudget(encodeBudget).Add, token);
        Assert.Throws<InvalidDataException>(() =>
            RgbaDdsMipChain.Encode(source, new GlbImportBudget(encodeBudget - 1).Add, token));
        const long decodeBudget = 40 * 8 + 2 * 65536;
        Assert.Single(RgbaDdsMipChain.Decode(dds, "exact", null, 4, new GlbImportBudget(decodeBudget).Add, token)
            .MipLevels);
        Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Decode(dds, "short", null, 4,
            new GlbImportBudget(decodeBudget - 1).Add, token));
        var charged = false;
        Assert.Throws<InvalidDataException>(() =>
            RgbaDdsMipChain.Decode(dds, "pixels", null, 3, _ => charged = true, token));
        Assert.False(charged);
    }

    /// <summary>Float, signed, array, cube, padded-row and alternate-alpha formats remain explicit refusals.</summary>
    /// <param name="field">The independent header field to replace.</param>
    /// <param name="value">Unsupported field value.</param>
    [Theory]
    [InlineData(128, 10u)]
    [InlineData(128, 13u)]
    [InlineData(128, 14u)]
    [InlineData(132, 4u)]
    [InlineData(136, 4u)]
    [InlineData(140, 2u)]
    [InlineData(144, 2u)]
    [InlineData(144, 3u)]
    [InlineData(144, 4u)]
    [InlineData(20, 24u)]
    public void UnsupportedWideLayoutsAreNotApproximated(int field, uint value)
    {
        var dds = Rgba16DdsFixture.Dds(2, 1, Repeat([0, 1, 2, 3], 2));
        Rgba16DdsFixture.Put(dds, field, value);
        var charged = false;
        Assert.Throws<NotSupportedException>(() => RgbaDdsMipChain.Decode(dds, "unsupported", null, 2,
            _ => charged = true, TestContext.Current.CancellationToken));
        Assert.False(charged);
    }

    /// <summary>Truncated or overlong pixel payloads and invalid source mip dimensions fail before pixel conversion begins.</summary>
    [Fact]
    public void MalformedChainsAreRejectedBeforePixelBudgetReservation()
    {
        var dds = Rgba16DdsFixture.Dds(2, 1, Repeat([0, 1, 2, 3], 2));
        var token = TestContext.Current.CancellationToken;
        foreach (var malformed in new[] { dds[..^1], dds.Concat(new byte[] { 0 }).ToArray() })
        {
            var charged = false;
            Assert.Throws<InvalidDataException>(() =>
                RgbaDdsMipChain.Decode(malformed, "bad", null, 2, _ => charged = true, token));
            Assert.False(charged);
        }

        var top = Rgba16DdsFixture.Png(2, 2, 6, 16, Repeat([0, 1, 2, 3], 4));
        var lower = Rgba16DdsFixture.Png(2, 1, 6, 16, Repeat([0, 1, 2, 3], 2));
        var source = new SceneImage("bad lower", top, mipLevels: [new SceneImageMipLevel(1, 1, lower)]);
        var reservations = new List<long>();
        Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Encode(source, reservations.Add, token));
        Assert.Equal(source.ByteLength + source.MipLevels[0].ByteLength, Assert.Single(reservations));
    }

    /// <summary>Cancellation before admission or supplied by budget reservation prevents returning a partial chain.</summary>
    [Fact]
    public void CancellationPrecedesPixelConversion()
    {
        var source = new SceneImage("cancel", Rgba16DdsFixture.Png(1, 1, 6, 16, [1, 2, 3, 4]));
        var token = new CancellationToken(true);
        var charged = false;
        Assert.Throws<OperationCanceledException>(() => RgbaDdsMipChain.Encode(source, _ => charged = true, token));
        Assert.Throws<OperationCanceledException>(() => RgbaDdsMipChain.Decode(Rgba16DdsFixture.Dds(1, 1, [1, 2, 3, 4]),
            "cancel", null, 1, _ => charged = true, token));
        Assert.False(charged);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(() =>
            RgbaDdsMipChain.Encode(source, _ => canceled.Cancel(), canceled.Token));
    }

    /// <summary>Repeats complete independent channel values to fill a small fixture level.</summary>
    /// <param name="pixel">The four original channel values.</param>
    /// <param name="count">Number of pixels.</param>
    /// <returns>Repeated RGBA source channels.</returns>
    private static ushort[] Repeat(ushort[] pixel, int count)
    {
        return Enumerable.Range(0, count).SelectMany(_ => pixel).ToArray();
    }

    /// <summary>Checks sixteen-bit PNG output through independent ushort pixel readback, including transparent RGB.</summary>
    /// <param name="png">Encoded result.</param>
    /// <param name="width">Expected width.</param>
    /// <param name="height">Expected height.</param>
    /// <param name="expected">All expected original channels in row order.</param>
    private static void AssertPixels(byte[] png, int width, int height, ushort[] expected)
    {
        Assert.Equal(16, png[24]);
        using var image = Image.Load<Rgba64>(png);
        Assert.Equal((width, height), (image.Width, image.Height));
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var pixel = image[x, y];
            var offset = (y * width + x) * 4;
            Assert.Equal(expected[offset], pixel.R);
            Assert.Equal(expected[offset + 1], pixel.G);
            Assert.Equal(expected[offset + 2], pixel.B);
            Assert.Equal(expected[offset + 3], pixel.A);
        }
    }
}
