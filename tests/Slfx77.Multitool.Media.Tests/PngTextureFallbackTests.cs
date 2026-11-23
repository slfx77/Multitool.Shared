// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises authored DDS and model planning with literal APNG samples at their actual caller boundaries.</summary>
public sealed class PngTextureFallbackTests
{
    /// <summary>Gets the active test lifetime.</summary>
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A single animated default image retains exact RGBA bytes and hidden color in either scan order.</summary>
    /// <param name="adam7">Whether the literal two-by-two samples use independent Adam7 pass rows.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SingleDefaultApngRetainsRgba8(bool adam7)
    {
        ushort[] samples = [17, 33, 65, 0, 99, 1, 2, 128, 255, 254, 253, 255, 4, 5, 6, 1];
        var png = PngTextureFixture.Create(2, 2, 6, 8, samples, adam7: adam7);
        var source = new SceneImage("single default", png);
        var original = source.CopyContent();
        var dds = RgbaDdsMipChain.Encode(source, static _ => { }, Token);
        Assert.Equal(128 + 16, dds.Length);
        Assert.Equal(samples.Select(value => (byte)value), dds.AsSpan(128).ToArray());
        Assert.Equal(original, source.CopyContent());
    }

    /// <summary>All sixteen-bit PNG organizations keep low bits and original-domain transparency through the fallback.</summary>
    /// <param name="color">The source grayscale/RGB/gray-alpha/RGBA organization.</param>
    /// <param name="transparency">Whether an exact original-domain tRNS marker is present.</param>
    /// <param name="adam7">Whether the independent fixture uses interlaced scan order.</param>
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, true, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, false)]
    [InlineData(4, false, false)]
    [InlineData(6, false, false)]
    [InlineData(0, false, true)]
    [InlineData(0, true, true)]
    [InlineData(2, false, true)]
    [InlineData(2, true, true)]
    [InlineData(4, false, true)]
    [InlineData(6, false, true)]
    public void SingleDefaultApngRetainsRgba16(int color, bool transparency, bool adam7)
    {
        ushort[] first = color switch
        {
            0 => [0x1200], 2 => [0x1200, 0x3401, 0x8000], 4 => [0x1200, 0],
            _ => [0x1200, 0x3401, 0x8000, 0]
        };
        ushort[] second = color switch
        {
            0 => [0x1201], 2 => [0x1201, 0x3401, 0x8000], 4 => [0x1201, 0x8001],
            _ => [0x1201, 0x3401, 0x8000, 0x8001]
        };
        ushort[] samples = [.. first, .. second, .. second, .. first];
        ushort[]? marker = transparency ? first : null;
        var png = PngTextureFixture.Create(2, 2, color, 16, samples, transparent: marker, adam7: adam7);
        var firstAlpha = transparency || color is 4 or 6 ? (ushort)0 : ushort.MaxValue;
        var secondAlpha = color is 4 or 6 ? (ushort)0x8001 : ushort.MaxValue;
        ushort[] firstRgba = color is 0 or 4
            ? [0x1200, 0x1200, 0x1200, firstAlpha]
            : [0x1200, 0x3401, 0x8000, firstAlpha];
        ushort[] secondRgba = color is 0 or 4
            ? [0x1201, 0x1201, 0x1201, secondAlpha]
            : [0x1201, 0x3401, 0x8000, secondAlpha];
        ushort[] expected = [.. firstRgba, .. secondRgba, .. secondRgba, .. firstRgba];
        var source = new SceneImage("wide default", png);
        Assert.Equal(Rgba16DdsFixture.Dds(2, 2, expected),
            RgbaDdsMipChain.Encode(source, static _ => { }, Token));
        Assert.Equal(png, source.CopyContent());
    }

    /// <summary>A narrow animated default expands by exactly 257 when another authored level requires wide storage.</summary>
    /// <param name="wideBase">Whether the wide data occurs in the base or the tail.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedDepthApngMipsPromoteWithoutChangingSamples(bool wideBase)
    {
        ushort[] narrow = [17, 128, 255, 0];
        ushort[] wide = [0x1200, 0x8001, 0xfffe, 1];
        var top = Enumerable.Range(0, 4).SelectMany(_ => wideBase ? wide : narrow).ToArray();
        var lower = wideBase ? narrow : wide;
        var source = new SceneImage("mixed", PngTextureFixture.Create(2, 2, 6, wideBase ? 16 : 8, top),
            mipLevels: [new SceneImageMipLevel(1, 1, PngTextureFixture.Create(1, 1, 6, wideBase ? 8 : 16, lower))]);
        var expectedTop = wideBase ? top : top.Select(value => (ushort)(value * 257)).ToArray();
        var expectedLower = wideBase ? lower.Select(value => (ushort)(value * 257)).ToArray() : lower;
        Assert.Equal(Rgba16DdsFixture.Dds(2, 2, expectedTop, expectedLower),
            RgbaDdsMipChain.Encode(source, static _ => { }, Token));
    }

    /// <summary>One animation with an excluded default and ordinary two-frame APNG both remain unsupported mips.</summary>
    /// <param name="animateRoot">Whether the default participates in animation.</param>
    /// <param name="animationFrames">The literal acTL frame count.</param>
    /// <param name="depth">The original sample precision.</param>
    [Theory]
    [InlineData(false, 1, 8)]
    [InlineData(false, 2, 8)]
    [InlineData(true, 2, 8)]
    [InlineData(false, 1, 16)]
    [InlineData(false, 2, 16)]
    [InlineData(true, 2, 16)]
    public void MultiplePhysicalImagesCannotBecomeOneMip(bool animateRoot, int animationFrames, int depth)
    {
        var png = PngTextureFixture.Create(1, 1, 6, depth, [17, 33, 65, 0], animateRoot, animationFrames);
        using var original = Image.Load<Rgba64>(new DecoderOptions { SkipMetadata = true, MaxFrames = 2 }, png);
        // ImageSharp 3.1.12 reports only the participating default with MaxFrames=2.
        // Its one-frame result is an accidental bounded-prefix acceptance, not a one-image fixture.
        Assert.Equal(animateRoot ? 1 : 2, original.Frames.Count);
        if (animateRoot)
        {
            AssertLiteralTwoFrameLayout(png, depth, -1);
            using var complete = Image.Load<Rgba64>(png);
            Assert.Equal(2, complete.Frames.Count);
        }

        var source = new SceneImage("animated", png);
        Assert.Throws<NotSupportedException>(() => RgbaDdsMipChain.Encode(source, static _ => { }, Token));
        Assert.Equal(png, source.CopyContent());
    }

    /// <summary>Selected malformed data is refused even when the old bounded decoder accidentally skipped the second frame.</summary>
    /// <param name="depth">The source precision.</param>
    /// <param name="frame">The zero-based selected physical frame to corrupt.</param>
    [Theory]
    [InlineData(8, 0)]
    [InlineData(8, 1)]
    [InlineData(16, 0)]
    [InlineData(16, 1)]
    public void MalformedSelectedFrameDoesNotBecomeCapabilityRefusal(int depth, int frame)
    {
        var png = PngTextureFixture.Create(1, 1, 6, depth, [17, 33, 65, 0], animationFrames: 2,
            corruptPhysicalFrame: frame);
        AssertLiteralTwoFrameLayout(png, depth, frame);
        var source = new SceneImage("corrupt", png);
        Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Encode(source, static _ => { }, Token));
        Assert.Equal(png, source.CopyContent());
        if (frame == 0)
        {
            Assert.ThrowsAny<ImageFormatException>(() => Image.Load<Rgba64>(
                new DecoderOptions { SkipMetadata = true, MaxFrames = 2 }, png));
        }
        else
        {
            using var bounded = Image.Load<Rgba64>(new DecoderOptions { SkipMetadata = true, MaxFrames = 2 }, png);
            Assert.Single(bounded.Frames);
            // The complete ImageSharp 3.1.12 decoder also accepts this truncated later zlib payload.
            // The independent fixture assertion and production refusal above define the corrected contract.
            using var complete = Image.Load<Rgba64>(png);
        }
    }

    /// <summary>A malformed third frame stays outside the original two-frame mip eligibility check.</summary>
    [Fact]
    public void UnselectedThirdFrameDoesNotChangeAnimationRefusal()
    {
        var png = PngTextureFixture.Create(1, 1, 6, 8, [17, 33, 65, 0], animationFrames: 3,
            corruptPhysicalFrame: 2);
        var source = new SceneImage("three frames", png);
        Assert.Throws<NotSupportedException>(() => RgbaDdsMipChain.Encode(source, static _ => { }, Token));
    }

    /// <summary>Texture fallback retains critical CRC validation while ancillary and terminal CRCs remain ignored.</summary>
    /// <param name="type">The independently corrupted chunk.</param>
    /// <param name="refused">Whether critical CRC policy rejects this chunk.</param>
    [Theory]
    [InlineData("IDAT", true)]
    [InlineData("fcTL", false)]
    [InlineData("tRNS", false)]
    [InlineData("IEND", false)]
    public void TextureFallbackPreservesCriticalCrcPolicy(string type, bool refused)
    {
        var png = PngTextureFixture.Create(1, 1, 0, 16, [0x1201], transparent: [0x1201]);
        PngTextureFixture.CorruptCrc(png, type);
        var source = new SceneImage("crc", png);
        if (refused)
        {
            Assert.Throws<InvalidDataException>(() => RgbaDdsMipChain.Encode(source, static _ => { }, Token));
        }
        else
        {
            Assert.Equal(Rgba16DdsFixture.Dds(1, 1, [0x1201, 0x1201, 0x1201, 0]),
                RgbaDdsMipChain.Encode(source, static _ => { }, Token));
        }
    }

    /// <summary>Missing IEND is now an explicit malformed-input refusal; the old decoder's tolerance is recorded separately.</summary>
    /// <param name="animated">Whether this is a controlled default image or a plain static PNG.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingIendIsMalformedInsteadOfWorkspaceRefusal(bool animated)
    {
        var complete = animated
            ? PngTextureFixture.Create(1, 1, 6, 8, [17, 33, 65, 0])
            : Rgba16DdsFixture.Png(1, 1, 6, 8, [17, 33, 65, 0]);
        var png = complete[..^12];
        using var original = Image.Load<Rgba32>(new DecoderOptions { SkipMetadata = true, MaxFrames = 2 }, png);
        Assert.Single(original.Frames);
        Assert.Throws<InvalidDataException>(() =>
            RgbaDdsMipChain.Encode(new SceneImage("no IEND", png), static _ => { }, Token));
    }

    /// <summary>Thousands of valid one-byte IDAT chunks retain samples within the unchanged exact DDS reservation.</summary>
    [Fact]
    public void FragmentedDefaultRetainsSamplesAtExistingBudget()
    {
        var samples = new ushort[1024 * 4];
        uint state = 0x3178b6ad;
        for (var index = 0; index < samples.Length; index++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            samples[index] = (ushort)(state & 255);
        }

        var png = PngTextureFixture.Create(1024, 1, 6, 8, samples, idatPayloadBytes: 1);
        var source = new SceneImage("fragmented default", png);
        const int headerBytes = 128;
        var budget = source.ByteLength * 3L + 1024 * 4 * 8 + 65536 + headerBytes;
        var dds = RgbaDdsMipChain.Encode(source, new GlbImportBudget(budget).Add, Token);
        Assert.Equal(samples.Select(value => (byte)value), dds.AsSpan(headerBytes).ToArray());
        Assert.Throws<InvalidDataException>(() =>
            RgbaDdsMipChain.Encode(source, new GlbImportBudget(budget - 1).Add, Token));
        Assert.Equal(png, source.CopyContent());
    }

    /// <summary>The merged borrowed view allocates bounded metadata and supports backward seeks across tiny source chunks.</summary>
    [Fact]
    public void FragmentedViewDoesNotAllocatePerChunkAndRetainsSeekableBytes()
    {
        var samples = new ushort[4096];
        uint state = 0x3178b6ad;
        for (var index = 0; index < samples.Length; index++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            samples[index] = (ushort)(state & 255);
        }

        var png = PngTextureFixture.Create(1024, 1, 6, 8, samples, idatPayloadBytes: 1);
        long start = -1, end = 0, compressed = 0;
        var chunks = 0;
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            if (png.AsSpan(offset + 4, 4).SequenceEqual("IDAT"u8))
            {
                if (start < 0)
                {
                    start = offset;
                }

                end = offset + length + 12;
                compressed += length;
                chunks++;
            }

            offset += length + 12;
        }

        Assert.True(chunks > 500);
        using var source = new MemoryStream(png, false);
        var prefix = png[..33];
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        using var view = new PngFrameReadStream(source, prefix, start, end, compressed, false, Token);
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert.True(allocated < 32768,
            $"Texture interval construction allocated {allocated} bytes for {chunks} chunks.");
        var expected = Rgba16DdsFixture.Png(1024, 1, 6, 8, samples);
        var actual = new byte[checked((int)view.Length)];
        view.ReadExactly(actual);
        Assert.Equal(expected, actual);
        foreach (var offset in new[] { expected.Length - 20, 42, expected.Length / 2, 0 })
        {
            view.Position = offset;
            var count = Math.Min(19, expected.Length - offset);
            view.ReadExactly(actual.AsSpan(0, count));
            Assert.Equal(expected.AsSpan(offset, count).ToArray(), actual.AsSpan(0, count).ToArray());
        }

        view.Dispose();
        Assert.True(source.CanRead);
    }

    /// <summary>The fallback uses exactly the existing authored-DDS reservation, with no raised allowance.</summary>
    /// <param name="depth">The authored precision and corresponding storage width.</param>
    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    public void SingleDefaultUsesExistingExactBudget(int depth)
    {
        var png = PngTextureFixture.Create(1, 1, 6, depth, [17, 33, 65, 0]);
        var source = new SceneImage("budget", png);
        var payload = depth == 16 ? 8 : 4;
        var header = depth == 16 ? 148 : 128;
        var budget = source.ByteLength * 3L + payload * 8 + 65536 + header;
        Assert.Equal(header + payload, RgbaDdsMipChain.Encode(source, new GlbImportBudget(budget).Add, Token).Length);
        Assert.Throws<InvalidDataException>(() =>
            RgbaDdsMipChain.Encode(source, new GlbImportBudget(budget - 1).Add, Token));
    }

    /// <summary>Read-triggered cancellation preserves the original request and borrowed source ownership.</summary>
    [Fact]
    public void CancellationDuringTextureFramingDoesNotRetireSource()
    {
        var png = PngTextureFixture.Create(1, 1, 6, 8, [17, 33, 65, 0]);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(Token);
        using var input = new SourceReadBoundedTestStream(png, 3, cancelAfterFirstRead: canceled);
        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            PngAnimationDecoder.ReadTexture(input, 1, 1, 4, 4 * 8 + 2L * png.Length + 65536, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Model PNG planning keeps its existing complete-static-image domain even when DDS accepts one APNG default.</summary>
    /// <param name="animateRoot">Whether the default is an animation frame.</param>
    /// <param name="frames">The number of declared animation frames.</param>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void ModelPlanningStillDeclinesEveryApng(bool animateRoot, int frames)
    {
        var source = new SceneImage("APNG", PngTextureFixture.Create(1, 1, 6, 8, [17, 33, 65, 0], animateRoot, frames));
        var plan = ModelGltfImages.Plan(source, 0, Token);
        Assert.False(plan.IsSupported);
        Assert.Throws<NotSupportedException>(() => ModelGltfImages.PreparePixels(plan, long.MaxValue, Token));
    }

    /// <summary>Independently checks the literal two-frame layout and inflates its exact filter-zero samples.</summary>
    /// <param name="png">The complete controlled-default fixture.</param>
    /// <param name="depth">Eight or sixteen authored bits.</param>
    /// <param name="corruptFrame">The deliberately malformed image, or minus one for two valid images.</param>
    private static void AssertLiteralTwoFrameLayout(byte[] png, int depth, int corruptFrame)
    {
        var chunks = new List<(string Type, byte[] Data)>();
        for (var offset = 8; offset < png.Length;)
        {
            Assert.InRange(png.Length - offset, 12, int.MaxValue);
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            Assert.InRange(length, 0, png.Length - offset - 12);
            chunks.Add((Encoding.ASCII.GetString(png, offset + 4, 4), png.AsSpan(offset + 8, length).ToArray()));
            offset += length + 12;
        }

        Assert.Equal(new[] { "IHDR", "acTL", "fcTL", "IDAT", "fcTL", "fdAT", "IEND" },
            chunks.Select(chunk => chunk.Type));
        Assert.Equal(new byte[] { 0, 0, 0, 2, 0, 0, 0, 0 }, chunks[1].Data);
        for (var frame = 0; frame < 2; frame++)
        {
            var control = chunks[frame == 0 ? 2 : 4].Data;
            Assert.Equal(26, control.Length);
            Assert.Equal((uint)frame, BinaryPrimitives.ReadUInt32BigEndian(control));
            Assert.Equal(1u, BinaryPrimitives.ReadUInt32BigEndian(control.AsSpan(4)));
            Assert.Equal(1u, BinaryPrimitives.ReadUInt32BigEndian(control.AsSpan(8)));
            Assert.Equal(new byte[8], control.AsSpan(12, 8).ToArray());
            Assert.Equal(new byte[] { 0, 1, 0, 60, 0, 0 }, control.AsSpan(20).ToArray());
            var compressed = frame == 0 ? chunks[3].Data : chunks[5].Data[4..];
            if (corruptFrame == frame)
            {
                Assert.Equal(new byte[] { 1, 2, 3 }, compressed);
                continue;
            }

            byte[] expected = depth == 8 ? [0, 17, 33, 65, 0] : [0, 0, 17, 0, 33, 0, 65, 0, 0];
            using var stored = new MemoryStream(compressed, false);
            using var zlib = new ZLibStream(stored, CompressionMode.Decompress);
            var pixels = new byte[expected.Length];
            zlib.ReadExactly(pixels);
            Assert.Equal(expected, pixels);
            Assert.Equal(-1, zlib.ReadByte());
        }

        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(chunks[5].Data));
        Assert.Empty(chunks[6].Data);
    }
}
