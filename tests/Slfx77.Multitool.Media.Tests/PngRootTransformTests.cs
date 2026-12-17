// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks root-only edits against literal PNG/APNG samples and the former generic RGBA8 encoder route.</summary>
public sealed class PngRootTransformTests
{
    /// <summary>A no-op retains the exact array, metadata, low-order source bits and unused tail after full validation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoOpRetainsOriginalArrayAndEveryByte(bool temporarilyEdit)
    {
        var chunks = Chunks(Static(16));
        chunks.Insert(1, ("sBIT", new byte[] { 12, 13, 14, 15 }));
        chunks.Insert(2, ("tEXt", "Note\0unchanged"u8.ToArray()));
        var png = Pack(chunks).Concat(new byte[] { 0xAB, 0xCD }).ToArray();
        var original = png.ToArray();
        var calls = 0;

        var result = PngExporter.TransformRootRgba8(png, (width, height, pixels) =>
        {
            calls++;
            Assert.Equal((1, 1, 4), (width, height, pixels.Length));
            Assert.Equal(new byte[] { 18, 86, 154, 128 }, pixels.ToArray());
            if (temporarilyEdit)
            {
                pixels.Span[0] ^= 1;
                pixels.Span[0] ^= 1;
            }
        }, TestContext.Current.CancellationToken);

        Assert.Equal(1, calls);
        Assert.Same(png, result);
        Assert.Equal(original, png);
    }

    /// <summary>Actual edits remove invalid sBIT while retaining gamma, text, safe-chunk ordering and source ownership.</summary>
    [Fact]
    public void EditDropsOnlySignificantBitDeclarationAndKeepsSampleColors()
    {
        var chunks = Chunks(Static(8));
        byte[] gamma = [0, 1, 0x86, 0xA0]; // 1.0: no gamma correction should change the working bytes.
        byte[] text = "Comment\0original text"u8.ToArray();
        chunks.Insert(1, ("sBIT", new byte[] { 4, 5, 6, 7 }));
        chunks.Insert(2, ("gAMA", gamma));
        chunks.Insert(3, ("tEXt", text));
        chunks.Insert(chunks.Count - 1, ("vpAg", new byte[] { 3, 5, 7 }));
        var png = Pack(chunks);
        var original = png.ToArray();

        var result = PngExporter.TransformRootRgba8(png, (_, _, pixels) =>
        {
            Assert.Equal(new byte[] { 18, 86, 154, 128 }, pixels.ToArray());
            pixels.Span[3] = 73;
        }, TestContext.Current.CancellationToken);

        Assert.NotSame(png, result);
        Assert.Equal(original, png);
        var actual = Chunks(result);
        Assert.DoesNotContain(actual, chunk => chunk.Type == "sBIT");
        Assert.Equal(gamma, Assert.Single(actual, chunk => chunk.Type == "gAMA").Data);
        Assert.Equal(text, Assert.Single(actual, chunk => chunk.Type == "tEXt").Data);
        Assert.Equal(new byte[] { 3, 5, 7 }, Assert.Single(actual, chunk => chunk.Type == "vpAg").Data);
        Assert.True(actual.FindIndex(chunk => chunk.Type == "tEXt") < actual.FindIndex(chunk => chunk.Type == "IDAT"));
        Assert.True(actual.FindIndex(chunk => chunk.Type == "vpAg") >
                    actual.FindLastIndex(chunk => chunk.Type == "IDAT"));
        using var decoded = Image.Load<Rgba32>(result);
        Assert.Equal(new Rgba32(18, 86, 154, 73), decoded[0, 0]);
    }

    /// <summary>
    ///     Eight-bit working edits preserve later displayed frames, original depth, delays, plays and default
    ///     participation.
    /// </summary>
    [Theory]
    [InlineData(8, true)]
    [InlineData(8, false)]
    [InlineData(16, true)]
    [InlineData(16, false)]
    public void AnimationRetainsLaterCanvasesAndGenericEightBitPrecision(int depth, bool animateRoot)
    {
        var png = PngTextureFixture.Create(1, 1, 6, depth, Samples(depth), animateRoot, 2);
        var chunks = Chunks(png);
        BinaryPrimitives.WriteUInt32BigEndian(chunks.Single(chunk => chunk.Type == "acTL").Data.AsSpan(4), 7);
        var controlIndex = 0;
        foreach (var control in chunks.Where(chunk => chunk.Type == "fcTL"))
        {
            BinaryPrimitives.WriteUInt16BigEndian(control.Data.AsSpan(20), (ushort)(6 + controlIndex));
            BinaryPrimitives.WriteUInt16BigEndian(control.Data.AsSpan(22),
                controlIndex++ == 0 ? (ushort)0 : ushort.MaxValue);
        }

        png = Pack(chunks);
        var original = png.ToArray();
        using var legacy = Image.Load<Rgba32>(png);
        legacy[0, 0] = new Rgba32(17, 33, 65, 99);
        using var legacyOutput = new MemoryStream();
        legacy.SaveAsPng(legacyOutput, new PngEncoder { ColorType = PngColorType.RgbWithAlpha });

        var result = PngExporter.TransformRootRgba8(png, (_, _, pixels) =>
            new byte[] { 17, 33, 65, 99 }.AsSpan().CopyTo(pixels.Span), TestContext.Current.CancellationToken);

        Assert.Equal(original, png);
        Assert.Equal(depth, result[24]);
        Assert.Equal(6, result[25]);
        using var expected = Image.Load<Rgba64>(legacyOutput.ToArray());
        using var actual = Image.Load<Rgba64>(result);
        Assert.Equal(animateRoot ? 2 : 3, actual.Frames.Count);
        Assert.Equal(expected.Frames.Count, actual.Frames.Count);
        for (var frame = 0; frame < actual.Frames.Count; frame++)
        {
            Assert.Equal(expected.Frames[frame][0, 0], actual.Frames[frame][0, 0]);
        }

        Assert.Equal(new Rgba64(17 * 257, 33 * 257, 65 * 257, 99 * 257), actual[0, 0]);
        Assert.Equal(new Rgba64(18 * 257, 86 * 257, 154 * 257, 128 * 257), actual.Frames[1][0, 0]);
        var encoded = Chunks(result);
        Assert.Equal(chunks.Single(chunk => chunk.Type == "acTL").Data,
            encoded.Single(chunk => chunk.Type == "acTL").Data);
        var beforeControls = chunks.Where(chunk => chunk.Type == "fcTL").ToArray();
        var afterControls = encoded.Where(chunk => chunk.Type == "fcTL").ToArray();
        for (var frame = 0; frame < beforeControls.Length; frame++)
        {
            Assert.Equal(beforeControls[frame].Data.AsSpan(20, 4).ToArray(),
                afterControls[frame].Data.AsSpan(20, 4).ToArray());
        }

        Assert.Equal(animateRoot,
            encoded.FindIndex(chunk => chunk.Type == "fcTL") < encoded.FindIndex(chunk => chunk.Type == "IDAT"));
    }

    /// <summary>Palette pixels retain hidden RGB and arbitrary eight-bit alpha after direct-color output.</summary>
    [Fact]
    public void PaletteRootEditRetainsHiddenColorAndFullAlphaPrecision()
    {
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACAgMAAAAP2OW3AAAABGdBTUEAAYagMeiWXwAAAAxQTFRFChQeFCg8/wAAAQIDAtOOngAAAAR0Uk5TAID//puHX3MAAAAMSURBVHicYxBg2AAAAOQAwSeo6FcAAAAASUVORK5CYII=");
        using var original = Image.Load<Rgba32>(png);
        var result = PngExporter.TransformRootRgba8(png, (_, _, pixels) => pixels.Span[3] = 91,
            TestContext.Current.CancellationToken);
        using var actual = Image.Load<Rgba32>(result);
        var first = original[0, 0];
        Assert.Equal(new Rgba32(first.R, first.G, first.B, 91), actual[0, 0]);
        Assert.Equal(original[1, 0], actual[1, 0]);
        Assert.Equal(original[0, 1], actual[0, 1]);
        Assert.Equal(original[1, 1], actual[1, 1]);
        Assert.Equal((byte)6, result[25]);
    }

    /// <summary>Complete malformed-frame validation precedes edits, including no-op callbacks.</summary>
    [Theory]
    [InlineData("later-frame")]
    [InlineData("missing-end")]
    [InlineData("signature")]
    public void MalformedSourceNeverInvokesCallback(string fault)
    {
        var png = fault == "later-frame"
            ? PngTextureFixture.Create(1, 1, 6, 8, Samples(8), animationFrames: 2, corruptPhysicalFrame: 1)
            : Static(8);
        if (fault == "missing-end")
        {
            png = png[..^12];
        }

        if (fault == "signature")
        {
            png[0] = 0;
        }

        var original = png.ToArray();
        var invoked = false;

        Assert.Throws<InvalidDataException>(() => PngExporter.TransformRootRgba8(png,
            (_, _, _) => invoked = true, TestContext.Current.CancellationToken));

        Assert.False(invoked);
        Assert.Equal(original, png);
    }

    /// <summary>Caller exceptions retain exact identity after edits to the separate owned root canvas.</summary>
    [Fact]
    public void CallbackFailureRetainsIdentityAndSource()
    {
        var png = Static(8);
        var original = png.ToArray();
        var failure = new IOException("Edit owner failed.");

        Assert.Same(failure, Assert.Throws<IOException>(() => PngExporter.TransformRootRgba8(png, (_, _, pixels) =>
        {
            pixels.Span[0] = 0;
            throw failure;
        }, TestContext.Current.CancellationToken)));

        Assert.Equal(original, png);
    }

    /// <summary>Cancellation after callback work prevents either edited output or a no-op source result.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CallbackCancellationWinsBeforePublication(bool edit)
    {
        var png = Static(8);
        var original = png.ToArray();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var failure = Assert.ThrowsAny<OperationCanceledException>(() => PngExporter.TransformRootRgba8(png,
            (_, _, pixels) =>
            {
                if (edit)
                {
                    pixels.Span[0] = 0;
                }

                cancellation.Cancel();
            }, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(original, png);
    }

    /// <summary>Null inputs and an already canceled request never reach image or callback work.</summary>
    [Fact]
    public void ArgumentAndInitialCancellationContractsAreExplicit()
    {
        Assert.Throws<ArgumentNullException>(() => PngExporter.TransformRootRgba8(null!, (_, _, _) => { }));
        Assert.Throws<ArgumentNullException>(() => PngExporter.TransformRootRgba8(Static(8), null!));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var invoked = false;
        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            PngExporter.TransformRootRgba8([], (_, _, _) => invoked = true, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.False(invoked);
    }

    /// <summary>Supplies literal straight-alpha samples whose high bytes match across source depths.</summary>
    private static ushort[] Samples(int depth)
    {
        return depth == 16 ? [0x1234, 0x5678, 0x9ABC, 0x8000] : [18, 86, 154, 128];
    }

    /// <summary>Builds an independently authored one-pixel static PNG.</summary>
    private static byte[] Static(int depth)
    {
        return Rgba16DdsFixture.Png(1, 1, 6, depth, Samples(depth));
    }

    /// <summary>Reads exact literal chunk payloads for independent ordering and metadata assertions.</summary>
    private static List<(string Type, byte[] Data)> Chunks(byte[] png)
    {
        var chunks = new List<(string Type, byte[] Data)>();
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            chunks.Add((Encoding.ASCII.GetString(png, offset + 4, 4), png.AsSpan(offset + 8, length).ToArray()));
            offset += length + 12;
        }

        return chunks;
    }

    /// <summary>Writes fixture chunks with independent bitwise CRCs after explicit metadata edits.</summary>
    private static byte[] Pack(List<(string Type, byte[] Data)> chunks)
    {
        using var output = new MemoryStream();
        output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Span<byte> field = stackalloc byte[4];
        foreach (var (type, data) in chunks)
        {
            BinaryPrimitives.WriteInt32BigEndian(field, data.Length);
            output.Write(field);
            var name = Encoding.ASCII.GetBytes(type);
            output.Write(name);
            output.Write(data);
            var crc = uint.MaxValue;
            foreach (var value in name.Concat(data))
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xEDB88320U);
                }
            }

            BinaryPrimitives.WriteUInt32BigEndian(field, ~crc);
            output.Write(field);
        }

        return output.ToArray();
    }
}
