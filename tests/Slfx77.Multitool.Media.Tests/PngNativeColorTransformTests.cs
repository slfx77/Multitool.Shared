// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ImageMagick;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks native normalization against authored samples, independent color equations and PNG profile rules.</summary>
public sealed class PngNativeColorTransformTests
{
    /// <summary>BMP density retains both authored positive axes, or the established 96-dpi default on both axes.</summary>
    /// <param name="xPerMeter">The signed horizontal pixels-per-meter field in the original BMP.</param>
    /// <param name="yPerMeter">The signed vertical pixels-per-meter field in the original BMP.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 11811)]
    [InlineData(5906, 0)]
    [InlineData(-1, 11811)]
    [InlineData(5906, -1)]
    [InlineData(5906, 11811)]
    public void BmpDensityRetainsAuthoredAxesOrExistingDefault(int xPerMeter, int yPerMeter)
    {
        // Complete 1x1 BGR24 BMP with a 40-byte DIB, one padding byte, and a literal red sample.
        byte[] encoded =
        [
            66, 77, 58, 0, 0, 0, 0, 0, 0, 0, 54, 0, 0, 0,
            40, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 24, 0,
            0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 191
        ];
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(38), xPerMeter);
        BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(42), yPerMeter);
        var original = encoded.ToArray();

        var actual = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);

        var density = Assert.Single(Chunks(actual), chunk => chunk.Type == "pHYs").Data;
        Assert.Equal(9, density.Length);
        var authored = xPerMeter > 0 && yPerMeter > 0;
        Assert.Equal(authored ? (uint)xPerMeter : 3780u, BinaryPrimitives.ReadUInt32BigEndian(density));
        Assert.Equal(authored ? (uint)yPerMeter : 3780u, BinaryPrimitives.ReadUInt32BigEndian(density.AsSpan(4)));
        Assert.Equal((byte)1, density[8]);
        using var pixels = Image.Load<Rgba32>(actual);
        Assert.Equal(new Rgba32(255, 0, 0, 255), pixels[0, 0]);
        Assert.Equal(original, encoded);

        // Preserve the old policy observation after exercising production; this is a parity assertion, not a new default.
        using var previous = Image.Load(encoded);
        using var previousOutput = new MemoryStream();
        previous.SaveAsPng(previousOutput);
        Assert.Equal(Assert.Single(Chunks(previousOutput.ToArray()), chunk => chunk.Type == "pHYs").Data, density);
    }

    /// <summary>
    ///     Linear gray becomes sRGB before brightness is baked, and the original profile survives as non-active
    ///     provenance.
    /// </summary>
    [Fact]
    public void LinearGrayProfileBakeUsesSrgbSamplesAndRetainsOriginalProfile()
    {
        var profile = GrayProfile(1);
        var encoded = ProfiledGrayPng(profile, false);
        var original = encoded.ToArray();

        var actual = PngExporter.BakeBrightnessIntoAlpha(encoded, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba32>(actual);
        var expected = SrgbByte(0x4000 / 65535d);
        AssertNeutral(decoded[0, 0], expected, 2);
        Assert.Equal(Math.Max(decoded[0, 0].R, Math.Max(decoded[0, 0].G, decoded[0, 0].B)), decoded[0, 0].A);
        Assert.InRange(decoded[0, 0].A, (byte)135, (byte)139);
        Assert.Equal((byte)6, actual[25]);
        AssertRgbProfileAndProvenance(actual, [profile]);
        Assert.Equal(original, encoded);
    }

    /// <summary>Gray ICC conversion precedes animation compositing, while brightness changes only the completed root canvas.</summary>
    [Fact]
    public void ProfiledGrayAnimationTransformsBeforeCompositionAndBakesOnlyRoot()
    {
        var profile = GrayProfile(1);
        var encoded = ProfiledGrayPng(profile, true);

        var actual = PngExporter.BakeBrightnessIntoAlpha(encoded, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba32>(actual);
        Assert.Equal(2, decoded.Frames.Count);
        var first = decoded.Frames[0][0, 0];
        var second = decoded.Frames[1][0, 0];
        var background = SrgbByte(0x4000 / 65535d);
        var foreground = SrgbByte(0x8000 / 65535d);
        var composed = (int)Math.Round((foreground * 128d + background * 127d) / 255d);
        AssertNeutral(first, background, 2);
        Assert.Equal(Math.Max(first.R, Math.Max(first.G, first.B)), first.A);
        AssertNeutral(second, composed, 2);
        Assert.Equal((byte)255, second.A);
        var chunks = Chunks(actual);
        var controls = chunks.Where(chunk => chunk.Type == "fcTL").ToArray();
        Assert.Equal(2, controls.Length);
        Assert.Equal((ushort)7, BinaryPrimitives.ReadUInt16BigEndian(controls[0].Data.AsSpan(20)));
        Assert.Equal((ushort)13, BinaryPrimitives.ReadUInt16BigEndian(controls[1].Data.AsSpan(20)));
        Assert.All(controls, control => Assert.Equal((ushort)100,
            BinaryPrimitives.ReadUInt16BigEndian(control.Data.AsSpan(22))));
        Assert.Equal(3u,
            BinaryPrimitives.ReadUInt32BigEndian(Assert.Single(chunks, chunk => chunk.Type == "acTL").Data.AsSpan(4)));
        AssertRgbProfileAndProvenance(actual, [profile]);
    }

    /// <summary>Normalization can retain a compatible gray profile without changing the authored sixteen-bit sample.</summary>
    /// <returns>Completion after sample precision, active ICC bytes and borrowed owners are checked.</returns>
    [Fact]
    public async Task GrayNormalizationRetainsCompatibleProfileAndLowOrderBits()
    {
        var profile = GrayProfile(1);
        var encoded = ProfiledGrayPng(profile, false, 0x1234);
        using var source = new MemoryStream(encoded, false);
        using var destination = new MemoryStream();

        await PngExporter.NormalizeAsync(source, destination, TestContext.Current.CancellationToken);

        var actual = destination.ToArray();
        Assert.Equal((byte)16, actual[24]);
        Assert.Equal((byte)0, actual[25]);
        using var decoded = Image.Load<L16>(actual);
        Assert.Equal((ushort)0x1234, decoded[0, 0].PackedValue);
        Assert.Equal(profile, ActiveProfile(actual));
        Assert.DoesNotContain(Chunks(actual), chunk => chunk.Type == "iTXt" &&
                                                       chunk.Data.AsSpan()
                                                           .StartsWith("Multitool original color profiles\0"u8));
        Assert.True(source.CanRead);
        Assert.True(destination.CanWrite);
    }

    /// <summary>Unprofiled YCCK JPEG uses the declared native CMYK conversion, checked against neutral and primary endpoints.</summary>
    [Fact]
    public void UnprofiledYcckJpegRetainsNeutralAndPrimaryEndpoints()
    {
        var encoded = YcckJpeg();
        var original = encoded.ToArray();
        Assert.Equal((byte)2, AdobeTransform(encoded));

        var actual = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba32>(actual);
        Rgba32[] expected =
        [
            new(255, 255, 255, 255), new(0, 0, 0, 255), new(255, 0, 0, 255),
            new(0, 255, 0, 255), new(0, 0, 255, 255), new(0, 255, 255, 255)
        ];
        Assert.Equal(96, decoded.Width);
        Assert.Equal(16, decoded.Height);
        for (var patch = 0; patch < expected.Length; patch++)
        {
            var pixel = decoded[patch * 16 + 8, 8];
            Assert.InRange(Math.Abs(pixel.R - expected[patch].R), 0, 3);
            Assert.InRange(Math.Abs(pixel.G - expected[patch].G), 0, 3);
            Assert.InRange(Math.Abs(pixel.B - expected[patch].B), 0, 3);
            Assert.Equal((byte)255, pixel.A);
        }

        Assert.Equal(original, encoded);
    }

    /// <summary>Independently authored uncompressed TIFF pages retain every gray word and their physical density.</summary>
    [Fact]
    public void MultipageGrayTiffRetainsSixteenBitWordsAndDensity()
    {
        ushort[][] samples = [[0x1234, 0x89ab], [0xabcd, 0x0101]];
        var encoded = GrayTiff(samples, [null, null]);

        var actual = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);

        Assert.Equal((byte)16, actual[24]);
        Assert.Equal((byte)4, actual[25]);
        using var decoded = Image.Load<Rgba64>(actual);
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(2, decoded.Width);
        Assert.Equal(1, decoded.Height);
        for (var frame = 0; frame < samples.Length; frame++)
        {
            for (var x = 0; x < samples[frame].Length; x++)
            {
                var sample = samples[frame][x];
                Assert.Equal(new Rgba64(sample, sample, sample, 65535), decoded.Frames[frame][x, 0]);
            }
        }

        var density = Assert.Single(Chunks(actual), chunk => chunk.Type == "pHYs").Data;
        Assert.Equal(11811u, BinaryPrimitives.ReadUInt32BigEndian(density));
        Assert.Equal(5906u, BinaryPrimitives.ReadUInt32BigEndian(density.AsSpan(4)));
        Assert.Equal((byte)1, density[8]);
    }

    /// <summary>Unequal TIFF pages retain exact samples, transparent padding and explicit original per-page dimensions.</summary>
    [Fact]
    public void UnequalTiffPagesRetainOriginalDimensionsAsProvenance()
    {
        var encoded = GrayTiff([[0x1234, 0x89ab], [0x4567]], [null, null]);

        var actual = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba64>(actual);
        Assert.Equal(2, decoded.Width);
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(new Rgba64(0x4567, 0x4567, 0x4567, 65535), decoded.Frames[1][0, 0]);
        Assert.Equal(new Rgba64(0, 0, 0, 0), decoded.Frames[1][1, 0]);
        var chunk = Assert.Single(Chunks(actual), item => item.Type == "iTXt" &&
                                                          item.Data.AsSpan().StartsWith("Multitool source pages\0"u8))
            .Data;
        using var provenance = JsonDocument.Parse(chunk.AsMemory("Multitool source pages".Length + 5));
        var pages = provenance.RootElement.GetProperty("pages").EnumerateArray().ToArray();
        Assert.Equal(2, pages.Length);
        Assert.Equal(2, pages[0].GetProperty("width").GetInt32());
        Assert.Equal(1, pages[1].GetProperty("width").GetInt32());
        Assert.All(pages, page =>
        {
            Assert.Equal(1, page.GetProperty("height").GetInt32());
            Assert.Equal(0, page.GetProperty("x").GetInt32());
            Assert.Equal(0, page.GetProperty("y").GetInt32());
            Assert.Equal(300, page.GetProperty("densityX").GetDouble());
            Assert.Equal(150, page.GetProperty("densityY").GetDouble());
        });
    }

    /// <summary>Both BigTIFF byte orders retain exact low bits, unequal page extents and authored density.</summary>
    /// <param name="bigEndian">Whether the fixture uses big-endian BigTIFF directory and sample fields.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BigTiffRetainsSixteenBitPagesAndDensity(bool bigEndian)
    {
        ushort[][] samples =
        [
            Enumerable.Range(0, 256).Select(value => (ushort)((value << 8) | (255 - value))).ToArray(),
            [0, 0x1234, ushort.MaxValue]
        ];
        var encoded = GrayBigTiff(samples, bigEndian);
        var original = encoded.ToArray();

        var actual = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);

        Assert.Equal((byte)16, actual[24]);
        using var decoded = Image.Load<Rgba64>(actual);
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(256, decoded.Width);
        Assert.Equal(1, decoded.Height);
        for (var frame = 0; frame < samples.Length; frame++)
        {
            for (var x = 0; x < samples[frame].Length; x++)
            {
                var value = samples[frame][x];
                Assert.Equal(new Rgba64(value, value, value, ushort.MaxValue), decoded.Frames[frame][x, 0]);
            }
        }

        for (var x = samples[1].Length; x < decoded.Width; x++)
        {
            Assert.Equal(new Rgba64(0, 0, 0, 0), decoded.Frames[1][x, 0]);
        }

        var density = Assert.Single(Chunks(actual), chunk => chunk.Type == "pHYs").Data;
        Assert.Equal(11811u, BinaryPrimitives.ReadUInt32BigEndian(density));
        Assert.Equal(5906u, BinaryPrimitives.ReadUInt32BigEndian(density.AsSpan(4)));
        Assert.Equal((byte)1, density[8]);
        var provenance = Assert.Single(Chunks(actual), chunk => chunk.Type == "iTXt" &&
                                                                chunk.Data.AsSpan()
                                                                    .StartsWith("Multitool source pages\0"u8)).Data;
        using var document = JsonDocument.Parse(provenance.AsMemory("Multitool source pages".Length + 5));
        var pages = document.RootElement.GetProperty("pages").EnumerateArray().ToArray();
        Assert.Equal(2, pages.Length);
        Assert.Equal(256, pages[0].GetProperty("width").GetInt32());
        Assert.Equal(3, pages[1].GetProperty("width").GetInt32());
        Assert.All(pages, page =>
        {
            Assert.Equal(1, page.GetProperty("height").GetInt32());
            Assert.Equal(300, page.GetProperty("densityX").GetDouble());
            Assert.Equal(150, page.GetProperty("densityY").GetDouble());
        });
        Assert.Equal(original, encoded);
    }

    /// <summary>BigTIFF follows the same brightness-to-alpha route with independently known neutral samples.</summary>
    /// <param name="bigEndian">Whether the fixture uses big-endian directory and sample fields.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BigTiffBrightnessBakeUsesKnownNeutralSamples(bool bigEndian)
    {
        var encoded = GrayBigTiff([[0, 0x8080, ushort.MaxValue]], bigEndian);

        var actual = PngExporter.BakeBrightnessIntoAlpha(encoded, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba32>(actual);
        Assert.Equal(1, decoded.Frames.Count);
        Assert.Equal(new Rgba32(0, 0, 0, 0), decoded[0, 0]);
        Assert.Equal(new Rgba32(128, 128, 128, 128), decoded[1, 0]);
        Assert.Equal(new Rgba32(255, 255, 255, 255), decoded[2, 0]);
    }

    /// <summary>Different TIFF page profiles require a common active RGB profile, with both originals retained separately.</summary>
    [Fact]
    public void DifferentGrayTiffProfilesUseCommonSrgbAndRetainEachOriginal()
    {
        var linear = GrayProfile(1);
        var square = GrayProfile(2);
        var encoded = GrayTiff([[0x8000, 0x8000], [0x8000, 0x8000]], [linear, square]);

        var actual = PngExporter.EnsurePng(encoded, TestContext.Current.CancellationToken);

        using var decoded = Image.Load<Rgba32>(actual);
        Assert.Equal(2, decoded.Frames.Count);
        var sample = 0x8000 / 65535d;
        AssertNeutral(decoded.Frames[0][0, 0], SrgbByte(sample), 2);
        AssertNeutral(decoded.Frames[1][0, 0], SrgbByte(sample * sample), 2);
        Assert.Equal((byte)255, decoded.Frames[0][0, 0].A);
        Assert.Equal((byte)255, decoded.Frames[1][0, 0].A);
        AssertRgbProfileAndProvenance(actual, [linear, square]);
    }

    /// <summary>Evaluates the standard sRGB transfer function independently of the native ICC engine.</summary>
    private static int SrgbByte(double linear)
    {
        var encoded = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1d / 2.4) - 0.055;
        return (int)Math.Round(encoded * 255);
    }

    /// <summary>Checks a neutral against its numeric oracle, allowing only small ICC and quantization rounding differences.</summary>
    private static void AssertNeutral(Rgba32 pixel, int expected, int tolerance)
    {
        Assert.InRange(Math.Abs(pixel.R - expected), 0, tolerance);
        Assert.InRange(Math.Abs(pixel.G - expected), 0, tolerance);
        Assert.InRange(Math.Abs(pixel.B - expected), 0, tolerance);
    }

    /// <summary>Authors an ICC v2 gray display profile with D50 white and an explicitly selected power-law tone curve.</summary>
    private static byte[] GrayProfile(ushort gamma)
    {
        var white = new byte[20];
        "XYZ "u8.CopyTo(white);
        BinaryPrimitives.WriteUInt32BigEndian(white.AsSpan(8), 0x0000f6d6);
        BinaryPrimitives.WriteUInt32BigEndian(white.AsSpan(12), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(white.AsSpan(16), 0x0000d32d);
        var curve = new byte[16];
        "curv"u8.CopyTo(curve);
        BinaryPrimitives.WriteUInt32BigEndian(curve.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16BigEndian(curve.AsSpan(12), checked((ushort)(gamma * 256)));
        var descriptionText = Encoding.ASCII.GetBytes("Authored gray test profile\0");
        var description = new byte[12 + descriptionText.Length + 78];
        "desc"u8.CopyTo(description);
        BinaryPrimitives.WriteUInt32BigEndian(description.AsSpan(8), (uint)descriptionText.Length);
        descriptionText.CopyTo(description, 12);
        byte[] copyright = [.. "text\0\0\0\0Authored test data\0"u8];
        (string Signature, byte[] Data)[] tags =
            [("desc", description), ("cprt", copyright), ("wtpt", white), ("kTRC", curve)];
        var size = 128 + 4 + 12 * tags.Length + tags.Sum(tag => (tag.Data.Length + 3) & ~3);
        var profile = new byte[size];
        BinaryPrimitives.WriteUInt32BigEndian(profile, (uint)size);
        BinaryPrimitives.WriteUInt32BigEndian(profile.AsSpan(8), 0x02100000);
        "mntrGRAYXYZ "u8.CopyTo(profile.AsSpan(12));
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(24), 2026);
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(28), 1);
        "acsp"u8.CopyTo(profile.AsSpan(36));
        white.AsSpan(8, 12).CopyTo(profile.AsSpan(68));
        BinaryPrimitives.WriteUInt32BigEndian(profile.AsSpan(128), (uint)tags.Length);
        var offset = 132 + 12 * tags.Length;
        for (var index = 0; index < tags.Length; index++)
        {
            var entry = profile.AsSpan(132 + index * 12, 12);
            Encoding.ASCII.GetBytes(tags[index].Signature).CopyTo(entry);
            BinaryPrimitives.WriteUInt32BigEndian(entry[4..], (uint)offset);
            BinaryPrimitives.WriteUInt32BigEndian(entry[8..], (uint)tags[index].Data.Length);
            tags[index].Data.CopyTo(profile, offset);
            offset += (tags[index].Data.Length + 3) & ~3;
        }

        return profile;
    }

    /// <summary>Authors a one-pixel PNG or two-frame APNG without invoking the production reader or writer.</summary>
    private static byte[] ProfiledGrayPng(byte[] profile, bool animated, ushort sample = 0x4000)
    {
        using var output = new MemoryStream();
        output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, 1);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 1);
        header[8] = 16;
        header[9] = animated ? (byte)4 : (byte)0;
        WriteChunk(output, "IHDR", header);
        WriteChunk(output, "iCCP", [.. "Authored gray\0\0"u8, .. Deflate(profile)]);
        if (animated)
        {
            byte[] animation = [0, 0, 0, 2, 0, 0, 0, 3];
            WriteChunk(output, "acTL", animation);
            WriteChunk(output, "fcTL", FrameControl(0, 7, false));
        }

        var row = new byte[animated ? 5 : 3];
        BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(1), sample);
        if (animated)
        {
            BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(3), 65535);
        }

        WriteChunk(output, "IDAT", Deflate(row));
        if (animated)
        {
            WriteChunk(output, "fcTL", FrameControl(1, 13, true));
            BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(1), 0x8000);
            BinaryPrimitives.WriteUInt16BigEndian(row.AsSpan(3), 0x8000);
            WriteChunk(output, "fdAT", [0, 0, 0, 2, .. Deflate(row)]);
        }

        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Authors APNG control with an exact delay and either root replacement or later-frame source-over blending.</summary>
    private static byte[] FrameControl(uint sequence, ushort delay, bool over)
    {
        var data = new byte[26];
        BinaryPrimitives.WriteUInt32BigEndian(data, sequence);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(20), delay);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(22), 100);
        data[25] = over ? (byte)1 : (byte)0;
        return data;
    }

    /// <summary>
    ///     Creates large constant CMYK patches; the test oracle is fixed subtractive-color endpoints, not an RGB
    ///     conversion.
    /// </summary>
    private static byte[] YcckJpeg()
    {
        byte[][] inks =
            [[0, 0, 0, 0], [0, 0, 0, 255], [0, 255, 255, 0], [255, 0, 255, 0], [255, 255, 0, 0], [255, 0, 0, 0]];
        var pixels = new byte[96 * 16 * 4];
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 96; x++)
            {
                inks[x / 16].CopyTo(pixels, (y * 96 + x) * 4);
            }
        }

        var settings = new PixelReadSettings(96, 16, StorageType.Char, "CMYK");
        settings.ReadSettings.ColorSpace = ColorSpace.CMYK;
        using var image = new MagickImage();
        image.ReadPixels(pixels, settings);
        image.Quality = 100;
        image.Settings.SetDefine(MagickFormat.Jpeg, "sampling-factor", "1x1");
        using var output = new MemoryStream();
        image.Write(output, MagickFormat.Jpeg);
        return output.ToArray();
    }

    /// <summary>Reads the JPEG Adobe transform marker so fixture generation cannot silently replace YCCK with RGB.</summary>
    private static byte AdobeTransform(byte[] jpeg)
    {
        Assert.Equal((byte)0xff, jpeg[0]);
        Assert.Equal((byte)0xd8, jpeg[1]);
        var offset = 2;
        while (offset < jpeg.Length)
        {
            Assert.Equal((byte)0xff, jpeg[offset++]);
            var marker = jpeg[offset++];
            if (marker == 0xda || marker == 0xd9)
            {
                break;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset));
            var payload = jpeg.AsSpan(offset + 2, length - 2);
            if (marker == 0xee && payload.StartsWith("Adobe"u8))
            {
                return payload[11];
            }

            offset += length;
        }

        throw new InvalidDataException("The authored JPEG did not contain an Adobe transform marker.");
    }

    /// <summary>Authors BigTIFF directly, including 64-bit IFD fields and inline rational density, without an image encoder.</summary>
    /// <param name="samples">One nonempty one-row array of literal unsigned gray words per page.</param>
    /// <param name="bigEndian">Whether every directory field and sample uses big-endian ordering.</param>
    /// <returns>Complete independent uncompressed BigTIFF bytes with eight-byte-aligned page starts.</returns>
    internal static byte[] GrayBigTiff(ushort[][] samples, bool bigEndian)
    {
        using var output = new MemoryStream();
        output.Write(bigEndian ? "MM"u8 : "II"u8);
        Number(43, 2);
        Number(8, 2);
        Number(0, 2);
        Number(16, 8);
        for (var frame = 0; frame < samples.Length; frame++)
        {
            const int entryCount = 13;
            var directoryEnd = checked((ulong)output.Position + 8 + entryCount * 20 + 8);
            var pixels = (directoryEnd + 7) & ~7ul;
            var next = checked((pixels + (ulong)samples[frame].Length * 2 + 7) & ~7ul);
            Number(entryCount, 8);
            Entry(256, 4, (uint)samples[frame].Length);
            Entry(257, 4, 1);
            Entry(258, 3, 16);
            Entry(259, 3, 1);
            Entry(262, 3, 1);
            Entry(273, 16, pixels);
            Entry(277, 3, 1);
            Entry(278, 4, 1);
            Entry(279, 16, (ulong)samples[frame].Length * 2);
            Entry(282, 5, 300);
            Entry(283, 5, 150);
            Entry(296, 3, 2);
            Entry(339, 3, 1);
            Number(frame + 1 < samples.Length ? next : 0, 8);
            Pad(pixels);
            foreach (var sample in samples[frame])
            {
                Number(sample, 2);
            }

            Pad(next);
        }

        return output.ToArray();

        void Entry(ushort tag, ushort type, ulong value)
        {
            Number(tag, 2);
            Number(type, 2);
            Number(1, 8);
            var length = type == 3 ? 2 : type is 4 or 5 ? 4 : 8;
            Number(value, length);
            if (type == 5)
            {
                Number(1, 4);
            }
            else
            {
                for (var index = length; index < 8; index++)
                {
                    output.WriteByte(0);
                }
            }
        }

        void Number(ulong value, int length)
        {
            for (var index = 0; index < length; index++)
            {
                var shift = (bigEndian ? length - index - 1 : index) * 8;
                output.WriteByte((byte)(value >> shift));
            }
        }

        void Pad(ulong end)
        {
            while ((ulong)output.Position < end)
            {
                output.WriteByte(0);
            }
        }
    }

    /// <summary>
    ///     Authors little-endian, uncompressed gray TIFF pages with exact words, explicit density and optional per-page
    ///     ICC data.
    /// </summary>
    private static byte[] GrayTiff(ushort[][] samples, byte[]?[] profiles)
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output, Encoding.ASCII, true);
        writer.Write((byte)'I');
        writer.Write((byte)'I');
        writer.Write((ushort)42);
        writer.Write(8u);
        for (var frame = 0; frame < samples.Length; frame++)
        {
            var entryCount = profiles[frame] is null ? 13 : 14;
            var ifd = output.Position;
            var extra = checked((uint)(ifd + 2 + entryCount * 12 + 4));
            var xResolution = extra;
            var yResolution = extra + 8;
            var profileOffset = extra + 16;
            var pixelOffset = checked(profileOffset + (uint)(profiles[frame]?.Length ?? 0));
            var nextIfd = checked(pixelOffset + (uint)(samples[frame].Length * 2));
            writer.Write((ushort)entryCount);
            TiffEntry(writer, 256, 4, 1, (uint)samples[frame].Length);
            TiffEntry(writer, 257, 4, 1, 1);
            TiffEntry(writer, 258, 3, 1, 16);
            TiffEntry(writer, 259, 3, 1, 1);
            TiffEntry(writer, 262, 3, 1, 1);
            TiffEntry(writer, 273, 4, 1, pixelOffset);
            TiffEntry(writer, 277, 3, 1, 1);
            TiffEntry(writer, 278, 4, 1, 1);
            TiffEntry(writer, 279, 4, 1, (uint)(samples[frame].Length * 2));
            TiffEntry(writer, 282, 5, 1, xResolution);
            TiffEntry(writer, 283, 5, 1, yResolution);
            TiffEntry(writer, 296, 3, 1, 2);
            TiffEntry(writer, 339, 3, 1, 1);
            if (profiles[frame] is { } profile)
            {
                TiffEntry(writer, 34675, 7, (uint)profile.Length, profileOffset);
            }

            writer.Write(frame + 1 < samples.Length ? nextIfd : 0u);
            writer.Write(300u);
            writer.Write(1u);
            writer.Write(150u);
            writer.Write(1u);
            if (profiles[frame] is { } profileBytes)
            {
                writer.Write(profileBytes);
            }

            foreach (var sample in samples[frame])
            {
                writer.Write(sample);
            }

            Assert.Equal(nextIfd, output.Position);
        }

        return output.ToArray();
    }

    /// <summary>Writes a TIFF entry whose scalar value or referenced offset occupies the four-byte value field.</summary>
    private static void TiffEntry(BinaryWriter writer, ushort tag, ushort type, uint count, uint value)
    {
        writer.Write(tag);
        writer.Write(type);
        writer.Write(count);
        writer.Write(value);
    }

    /// <summary>Checks legal active RGB ICC framing and exact separately archived source profiles for each source frame.</summary>
    private static void AssertRgbProfileAndProvenance(byte[] png, byte[][] expectedProfiles)
    {
        var active = ActiveProfile(png);
        Assert.True(active.AsSpan(16, 4).SequenceEqual("RGB "u8));
        Assert.True(active.AsSpan(36, 4).SequenceEqual("acsp"u8));
        var provenance = Assert.Single(Chunks(png), chunk => chunk.Type == "iTXt" &&
                                                             chunk.Data.AsSpan()
                                                                 .StartsWith("Multitool original color profiles\0"u8))
            .Data;
        var keywordEnd = provenance.AsSpan().IndexOf((byte)0);
        Assert.Equal((byte)1, provenance[keywordEnd + 1]);
        Assert.Equal((byte)0, provenance[keywordEnd + 2]);
        var textOffset = keywordEnd + 3;
        textOffset += provenance.AsSpan(textOffset).IndexOf((byte)0) + 1;
        textOffset += provenance.AsSpan(textOffset).IndexOf((byte)0) + 1;
        using var document = JsonDocument.Parse(Inflate(provenance.AsSpan(textOffset).ToArray()));
        Assert.Contains("provenance", document.RootElement.GetProperty("policy").GetString() ?? string.Empty);
        var profiles = document.RootElement.GetProperty("profiles").EnumerateArray().ToArray();
        Assert.Equal(expectedProfiles.Length, profiles.Length);
        for (var index = 0; index < expectedProfiles.Length; index++)
        {
            Assert.Equal(index, profiles[index].GetProperty("frame").GetInt32());
            Assert.Equal(expectedProfiles[index],
                Convert.FromBase64String(profiles[index].GetProperty("base64").GetString()!));
            Assert.False(active.AsSpan().SequenceEqual(expectedProfiles[index]));
        }
    }

    /// <summary>Inflates the sole active ICC chunk using only its PNG framing.</summary>
    private static byte[] ActiveProfile(byte[] png)
    {
        var data = Assert.Single(Chunks(png), chunk => chunk.Type == "iCCP").Data;
        var nameEnd = data.AsSpan().IndexOf((byte)0);
        Assert.InRange(nameEnd, 1, 79);
        Assert.Equal((byte)0, data[nameEnd + 1]);
        return Inflate(data.AsSpan(nameEnd + 2).ToArray());
    }

    /// <summary>Creates a zlib stream for tiny authored fixture payloads.</summary>
    private static byte[] Deflate(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var compressor = new ZLibStream(output, CompressionLevel.Optimal, true))
        {
            compressor.Write(bytes);
        }

        return output.ToArray();
    }

    /// <summary>Expands metadata from a tiny test output independently of production metadata parsing.</summary>
    private static byte[] Inflate(byte[] bytes)
    {
        using var source = new MemoryStream(bytes, false);
        using var inflater = new ZLibStream(source, CompressionMode.Decompress);
        using var destination = new MemoryStream();
        inflater.CopyTo(destination);
        return destination.ToArray();
    }

    /// <summary>Writes an independently checksummed PNG fixture chunk.</summary>
    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(number, (uint)data.Length);
        output.Write(number);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        var crc = 0xffffffff;
        foreach (var value in typeBytes.Concat(data))
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0);
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
        output.Write(number);
    }

    /// <summary>Reads output chunk envelopes without relying on the production parser or native decoder.</summary>
    private static List<(string Type, byte[] Data)> Chunks(byte[] png)
    {
        var chunks = new List<(string Type, byte[] Data)>();
        var offset = 8;
        while (offset < png.Length)
        {
            var count = checked((int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset)));
            chunks.Add((Encoding.ASCII.GetString(png, offset + 4, 4), png.AsSpan(offset + 8, count).ToArray()));
            offset = checked(offset + count + 12);
        }

        Assert.Equal(png.Length, offset);
        return chunks;
    }
}
