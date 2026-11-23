using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks canonical DDS layout, explicit unsupported cases, ownership and bounded conversion admission.</summary>
public sealed class RgbaDdsMipChainTests
{
    /// <summary>Ordinary eight-bit authored chains retain the complete existing legacy DDS representation byte for byte.</summary>
    [Fact]
    public void OrdinaryEightBitEncodingKeepsLegacyBytes()
    {
        var expected = Canonical();
        var source = Decode(expected);
        Assert.Equal(expected, RgbaDdsMipChain.Encode(source, static _ => { }, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Independently authored legacy and DX10 layouts retain exact pixels at both levels without borrowing input
    ///     storage.
    /// </summary>
    /// <param name="dxgiFormat">Zero selects legacy masks; otherwise selects RGBA8 UNORM or SRGB DX10.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(28)]
    [InlineData(29)]
    public void CanonicalLayoutsRetainOwnedAuthoredPixels(int dxgiFormat)
    {
        var bytes = Canonical(dxgiFormat);
        long charged = 0;
        var image = RgbaDdsMipChain.Decode(bytes, "authored", "{\"source\":7}", 4,
            value => charged += value, TestContext.Current.CancellationToken);
        Array.Clear(bytes);
        Assert.True(charged >= 20);
        Assert.Equal("{\"source\":7}", image.ExtrasJson);
        AssertPixel(image.CopyContent(), 2, 2, [241, 13, 37, 127]);
        var mip = Assert.Single(image.MipLevels);
        Assert.Equal(1, mip.Width);
        Assert.Equal(1, mip.Height);
        AssertPixel(mip.CopyContent(), 1, 1, [7, 211, 83, 61]);
    }

    /// <summary>Unsupported resource and pixel layouts fail explicitly before output budget is consumed.</summary>
    /// <param name="field">Header field to replace.</param>
    /// <param name="value">Unsupported field value.</param>
    [Theory]
    [InlineData(112, 0x200u)]
    [InlineData(24, 2u)]
    [InlineData(92, 0xff0000u)]
    [InlineData(20, 16u)]
    [InlineData(8, 0xa100fu)]
    public void UnsupportedLegacyLayoutsAreNotApproximated(int field, uint value)
    {
        var bytes = Canonical();
        Put(bytes, field, value);
        var charged = false;
        Assert.Throws<NotSupportedException>(() => RgbaDdsMipChain.Decode(bytes, "bad", null, 4,
            _ => charged = true, TestContext.Current.CancellationToken));
        Assert.False(charged);
    }

    /// <summary>
    ///     Compression, arrays, cube flags and alternate alpha interpretations are outside canonical decoded RGBA8
    ///     support.
    /// </summary>
    /// <param name="field">DX10 field to replace.</param>
    /// <param name="value">Unsupported value.</param>
    [Theory]
    [InlineData(128, 71u)]
    [InlineData(132, 4u)]
    [InlineData(136, 4u)]
    [InlineData(140, 2u)]
    [InlineData(144, 2u)]
    public void UnsupportedDx10LayoutsAreNotApproximated(int field, uint value)
    {
        var bytes = Canonical(28);
        Put(bytes, field, value);
        Assert.Throws<NotSupportedException>(() => Decode(bytes));
    }

    /// <summary>The entire declared mip payload must exist exactly once and the chain must end no later than one pixel.</summary>
    /// <param name="mutation">Independent framing defect.</param>
    [Theory]
    [InlineData("truncated")]
    [InlineData("trailing")]
    [InlineData("count")]
    [InlineData("past-tail")]
    [InlineData("zero-dimension")]
    public void MalformedLayoutsFailBeforeEncoding(string mutation)
    {
        var bytes = Canonical();
        switch (mutation)
        {
            case "truncated": bytes = bytes[..^1]; break;
            case "trailing": bytes = [.. bytes, 0]; break;
            case "count": Put(bytes, 28, uint.MaxValue); break;
            case "past-tail": Put(bytes, 28, 3); break;
            case "zero-dimension": Put(bytes, 16, 0); break;
        }

        var failure = Record.Exception(() => Decode(bytes));
        Assert.True(failure is InvalidDataException or OverflowException);
    }

    /// <summary>Pixel and aggregate byte limits refuse decoding before PNG outputs are allocated.</summary>
    [Fact]
    public void PixelAndAggregateBudgetsRejectBeforeConversion()
    {
        var bytes = Canonical();
        var charged = false;
        Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Decode(bytes, "pixels", null, 3,
            _ => charged = true, TestContext.Current.CancellationToken));
        Assert.False(charged);
        var expected = new InvalidDataException("budget exhausted");
        Assert.Same(expected, Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Decode(bytes,
            "bytes", null, 4, _ => throw expected, TestContext.Current.CancellationToken)));
        var source = Decode(bytes);
        Assert.Same(expected, Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Encode(source,
            _ => throw expected, TestContext.Current.CancellationToken)));
    }

    /// <summary>
    ///     The complete conversion fits its exact declared budget; a malformed tail is rejected before consuming any of
    ///     it.
    /// </summary>
    [Fact]
    public void ExactBudgetIncludesAllLevelsAndMalformedTailIsNotAdmitted()
    {
        var bytes = Canonical();
        const long expected = 20 * 8 + 2 * 65536;
        var exact = new GlbImportBudget(expected);
        Assert.Single(RgbaDdsMipChain.Decode(bytes, "exact", null, 4, exact.Add,
            TestContext.Current.CancellationToken).MipLevels);
        var shortBudget = new GlbImportBudget(expected - 1);
        Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Decode(bytes, "short", null, 4,
            shortBudget.Add, TestContext.Current.CancellationToken));
        var malformed = bytes[..^1];
        var charged = false;
        Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Decode(malformed, "tail", null, 4,
            _ => charged = true, TestContext.Current.CancellationToken));
        Assert.False(charged);
    }

    /// <summary>Pre-cancellation prevents both conversions and any caller budget mutation.</summary>
    [Fact]
    public async Task PreCancellationStopsBeforeBudgetAndInputMutation()
    {
        var bytes = Canonical();
        var original = (byte[])bytes.Clone();
        var source = Decode(bytes);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var charged = false;
        Assert.ThrowsAny<OperationCanceledException>(() => RgbaDdsMipChain.Decode(bytes, "canceled", null,
            4, _ => charged = true, canceled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => RgbaDdsMipChain.Encode(source,
            _ => charged = true, canceled.Token));
        Assert.False(charged);
        Assert.Equal(original, bytes);
    }

    /// <summary>Sixteen-bit authored PNG samples select straight-alpha RGBA16 DDS rather than losing their low bits.</summary>
    [Fact]
    public void HigherPrecisionPngCannotBeDownconvertedSilently()
    {
        using var image = new Image<Rgba64>(2, 2);
        image[0, 0] = new Rgba64(0x1200, 0x1201, 0x8001, 0);
        using var encoded = new MemoryStream();
        image.Save(encoded, new PngEncoder { BitDepth = PngBitDepth.Bit16, ColorType = PngColorType.RgbWithAlpha });
        var source = new SceneImage("precision", encoded.ToArray());
        var dds = RgbaDdsMipChain.Encode(source, static _ => { }, TestContext.Current.CancellationToken);
        Assert.Equal(11u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(128, 4)));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(144, 4)));
        Assert.Equal(new byte[] { 0, 0x12, 1, 0x12, 1, 0x80, 0, 0 }, dds.AsSpan(148, 8).ToArray());
    }

    /// <summary>Decodes one admitted tiny fixture using an effectively unlimited test accounting callback.</summary>
    private static SceneImage Decode(byte[] bytes)
    {
        return RgbaDdsMipChain.Decode(bytes, "test", null, 4,
            static _ => { }, TestContext.Current.CancellationToken);
    }

    /// <summary>Constructs a standard two-level DDS independently from the production writer.</summary>
    private static byte[] Canonical(int dxgiFormat = 0)
    {
        var offset = dxgiFormat == 0 ? 128 : 148;
        var bytes = new byte[offset + 20];
        "DDS "u8.CopyTo(bytes);
        Put(bytes, 4, 124);
        Put(bytes, 8, 0x2100f);
        Put(bytes, 12, 2);
        Put(bytes, 16, 2);
        Put(bytes, 20, 8);
        Put(bytes, 28, 2);
        Put(bytes, 76, 32);
        Put(bytes, 108, 0x401008);
        if (dxgiFormat == 0)
        {
            Put(bytes, 80, 0x41);
            Put(bytes, 88, 32);
            Put(bytes, 92, 0xff);
            Put(bytes, 96, 0xff00);
            Put(bytes, 100, 0xff0000);
            Put(bytes, 104, 0xff000000);
        }
        else
        {
            Put(bytes, 80, 4);
            Put(bytes, 84, 0x30315844);
            Put(bytes, 128, (uint)dxgiFormat);
            Put(bytes, 132, 3);
            Put(bytes, 140, 1);
            Put(bytes, 144, 1);
        }

        ReadOnlySpan<byte> top = [241, 13, 37, 127];
        for (var index = 0; index < 4; index++)
        {
            top.CopyTo(bytes.AsSpan(offset + index * 4));
        }

        ReadOnlySpan<byte> lower = [7, 211, 83, 61];
        lower.CopyTo(bytes.AsSpan(offset + 16));
        return bytes;
    }

    /// <summary>Writes one independent fixture header field.</summary>
    private static void Put(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);
    }

    /// <summary>Verifies decoded pixels, including straight-alpha channels, independently from DDS conversion.</summary>
    private static void AssertPixel(byte[] png, int width, int height, byte[] rgba)
    {
        using var image = Image.Load<Rgba32>(png);
        Assert.Equal(width, image.Width);
        Assert.Equal(height, image.Height);
        var actual = new byte[width * height * 4];
        image.CopyPixelDataTo(actual);
        for (var index = 0; index < width * height; index++)
        {
            Assert.Equal(rgba, actual.AsSpan(index * 4, 4).ToArray());
        }
    }
}
