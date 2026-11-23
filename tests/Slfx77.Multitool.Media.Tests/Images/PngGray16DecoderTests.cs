using System.Buffers.Binary;
using System.IO.Compression;
using SixLabors.ImageSharp;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Checks that PNG grayscale16 decoding preserves original integer samples before transparency expansion.</summary>
public sealed class PngGray16DecoderTests
{
    private static readonly byte[] BoundarySamples = [0, 0, 0, 128, 1, 128, 255, 255];
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    /// <summary>
    ///     Every possible grayscale sample survives the pinned decoder, including transparent values and adjacent low
    ///     bits.
    /// </summary>
    /// <param name="transparency">Whether the original sample 32768 is declared transparent.</param>
    /// <param name="portable">Whether to exercise the bounded sample decoder directly.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AllSixteenBitValuesSurviveWithoutColorConversion(bool transparency, bool portable)
    {
        var values = Enumerable.Range(0, 65536).Select(static value => (ushort)value).ToArray();
        var encoded = Encode(256, values, transparency ? 32768 : null);
        var original = encoded.ToArray();
        var decoded = portable
            ? PngGray16Decoder.DecodeDefaultImage(encoded, 256, 256, TestContext.Current.CancellationToken)
            : PngGray16Decoder.Decode(encoded, 256, 256, TestContext.Current.CancellationToken);
        Assert.Equal(65536 * 2, decoded.Length);
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(values[index], BinaryPrimitives.ReadUInt16LittleEndian(decoded.AsSpan(index * 2, 2)));
        }

        Assert.Equal(original, encoded);
    }

    /// <summary>Transparency markers never erase the matching sample before the native expansion helper applies alpha.</summary>
    /// <param name="marker">A zero, adjacent midrange or maximum original transparent sample.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(32768)]
    [InlineData(32769)]
    [InlineData(65535)]
    public void TransparencyRetainsExactOriginalSamples(ushort marker)
    {
        var encoded = Encode(4, [0, 32768, 32769, 65535], marker);
        var decoded = PngGray16Decoder.Decode(encoded, 4, 1, TestContext.Current.CancellationToken);
        encoded.AsSpan().Clear();
        Assert.Equal(BoundarySamples, decoded);
    }

    /// <summary>Header mismatches cannot silently select another source pixel organization or a different output size.</summary>
    [Fact]
    public void InvalidHeadersAndDimensionMismatchesAreRejectedBeforeDecode()
    {
        var encoded = Encode(2, [32768, 32769], null);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.Decode(encoded, 1, 2, token));
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.Decode(encoded, 1, 1, token));
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.Decode(encoded[..32], 2, 1, token));
        encoded[24] = 8;
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.Decode(encoded, 2, 1, token));
        encoded[24] = 16;
        encoded[25] = 4;
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.Decode(encoded, 2, 1, token));
        encoded[25] = 0;
        encoded[0] = 0;
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.Decode(encoded, 2, 1, token));
    }

    /// <summary>Managed payload preflight uses wide arithmetic and never requires allocating an oversized fixture.</summary>
    [Fact]
    public void OversizedAndInvalidDimensionsAreRejectedWithoutAllocation()
    {
        Assert.Equal(12, PngGray16Decoder.GetPixelByteCount(3, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => PngGray16Decoder.GetPixelByteCount(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PngGray16Decoder.GetPixelByteCount(1, -1));
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.GetPixelByteCount(int.MaxValue, int.MaxValue));
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.GetPixelByteCount(Array.MaxLength / 2 + 1, 1));
        Assert.Throws<ArgumentNullException>(() =>
            PngGray16Decoder.Decode(null!, 1, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation precedes image inspection and output allocation while preserving the caller's token.</summary>
    [Fact]
    public void CancellationPrecedesHeaderValidation()
    {
        var token = new CancellationToken(true);
        var failure = Assert.Throws<OperationCanceledException>(() => PngGray16Decoder.Decode([], 1, 1, token));
        Assert.Equal(token, failure.CancellationToken);
    }

    /// <summary>Every filter preserves literal words across rows and all seven interlace passes.</summary>
    /// <param name="filter">The PNG scanline filter.</param>
    /// <param name="interlaced">Whether the fixture contains all seven Adam7 passes.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void PortableFiltersAndAdam7PreserveOriginalWords(int filter, bool interlaced)
    {
        var values = Samples(17, 13);
        var encoded = Encode(17, values, values[25], filter, interlaced, 3);
        var decoded = PngGray16Decoder.DecodeDefaultImage(encoded, 17, 13, TestContext.Current.CancellationToken);
        AssertWords(values, decoded);
    }

    /// <summary>Empty Adam7 passes consume no filter or payload bytes for narrow and odd canvas dimensions.</summary>
    /// <param name="width">The original canvas width.</param>
    /// <param name="height">The original canvas height.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 9)]
    [InlineData(9, 1)]
    [InlineData(3, 5)]
    public void PortableAdam7SkipsEmptyPasses(int width, int height)
    {
        var values = Samples(width, height);
        var encoded = Encode(width, values, null, 4, true, 1);
        AssertWords(values, PngGray16Decoder.DecodeDefaultImage(encoded, width, height,
            TestContext.Current.CancellationToken));
    }

    /// <summary>The actual old allocation gate decodes exact two-MiB samples without requiring the Q16 allowance.</summary>
    [Fact]
    public void LargeImageUsesPortableFallbackWithinOriginalAllowance()
    {
        var values = Samples(1024, 1024);
        var encoded = Encode(1024, values, values[513], 4, true, 65536);
        Assert.False(StaticImagePixels.Fits(1024, 1024, 2, encoded.LongLength, 4L * 1024 * 1024));
        AssertWords(values, PngGray16Decoder.Decode(encoded, 1024, 1024, TestContext.Current.CancellationToken));
    }

    /// <summary>Literal Paeth residuals exercise both tie rules without sharing a predictor with the fixture writer.</summary>
    [Fact]
    public void PortablePaethTieRulesMatchLiteralResiduals()
    {
        using var output = new MemoryStream();
        WriteHeader(output, 3, 2, false);
        Chunk(output, "IDAT"u8, Compress([4, 10, 10, 5, 246, 241, 0, 4, 246, 5, 100, 100, 186, 206]));
        Chunk(output, "IEND"u8, []);
        AssertWords([0x0a0a, 0x0f00, 0, 0x000f, 0x6464, 0x1e32],
            PngGray16Decoder.DecodeDefaultImage(output.ToArray(), 3, 2, TestContext.Current.CancellationToken));
    }

    /// <summary>Both APNG arrangements return the full original IDAT canvas, never the later fdAT image.</summary>
    /// <param name="defaultAnimated">Whether an fcTL before IDAT includes the default image in the animation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimationPreservesOriginalDefaultImage(bool defaultAnimated)
    {
        var values = new ushort[] { 32768, 32769 };
        using var output = new MemoryStream();
        WriteHeader(output, 2, 1, false);
        Span<byte> animation = stackalloc byte[8];
        animation.Clear();
        BinaryPrimitives.WriteInt32BigEndian(animation, defaultAnimated ? 2 : 1);
        Chunk(output, "acTL"u8, animation);
        if (defaultAnimated)
        {
            FrameControl(output, 0);
        }

        Chunk(output, "IDAT"u8, Compress([0, 128, 0, 128, 1]));
        FrameControl(output, defaultAnimated ? 1 : 0);
        using var frame = new MemoryStream();
        Span<byte> sequence = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(sequence, defaultAnimated ? 2 : 1);
        frame.Write(sequence);
        frame.Write(Compress([0, 0, 0, 255, 255]));
        Chunk(output, "fdAT"u8, frame.ToArray());
        Chunk(output, "IEND"u8, []);
        AssertWords(values, PngGray16Decoder.Decode(output.ToArray(), 2, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed inflated extents and damaged zlib trailers cannot be mistaken for complete Gray16 samples.</summary>
    /// <param name="damage">The independently introduced compressed-stream defect.</param>
    [Theory]
    [InlineData("filter")]
    [InlineData("missing-filter")]
    [InlineData("short-row")]
    [InlineData("extra-row")]
    [InlineData("checksum")]
    [InlineData("truncated-zlib")]
    public void PortableMalformedImageDataIsRejected(string damage)
    {
        byte[] rows = damage switch
        {
            "filter" => [5, 128, 0, 128, 1],
            "missing-filter" => [],
            "short-row" => [0, 128, 0, 128],
            "extra-row" => [0, 128, 0, 128, 1, 0],
            _ => [0, 128, 0, 128, 1]
        };
        var compressed = Compress(rows);
        if (damage == "checksum")
        {
            compressed[^1] ^= 1;
        }

        if (damage == "truncated-zlib")
        {
            compressed = compressed[..^4];
        }

        using var output = new MemoryStream();
        WriteHeader(output, 2, 1, false);
        Chunk(output, "IDAT"u8, compressed);
        Chunk(output, "IEND"u8, []);
        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.DecodeDefaultImage(output.ToArray(), 2, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Damaged chunk envelopes or a separated IDAT run are refused before pixel allocation.</summary>
    /// <param name="damage">The independently introduced container defect.</param>
    [Theory]
    [InlineData("crc")]
    [InlineData("truncated-chunk")]
    [InlineData("separated-idat")]
    public void PortableMalformedChunkFramingIsRejected(string damage)
    {
        using var output = new MemoryStream();
        WriteHeader(output, 2, 1, false);
        var data = Compress([0, 128, 0, 128, 1]);
        Chunk(output, "IDAT"u8, data.AsSpan(0, 3));
        if (damage == "separated-idat")
        {
            Chunk(output, "tEXt"u8, "a\0b"u8);
        }

        Chunk(output, "IDAT"u8, data.AsSpan(3));
        Chunk(output, "IEND"u8, []);
        var encoded = output.ToArray();
        if (damage == "crc")
        {
            encoded[41] ^= 1;
        }

        if (damage == "truncated-chunk")
        {
            encoded = encoded[..^1];
        }

        Assert.Throws<InvalidDataException>(() => PngGray16Decoder.DecodeDefaultImage(encoded, 2, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Compressed delivery observes cancellation between reads and never takes ownership of source bytes.</summary>
    [Fact]
    public void PortableCompressedReadsPreserveCancellationAndSource()
    {
        var encoded = Encode(2, [32768, 32769], null, split: 1);
        var original = encoded.ToArray();
        using var cancellation = new CancellationTokenSource();
        using var source = new PngDefaultImageDataStream(encoded, cancellation.Token);
        var buffer = new byte[16];
        Assert.Equal(1, source.Read(buffer));
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() => source.Read(buffer));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        source.Dispose();
        Assert.Equal(original, encoded);
    }

    /// <summary>Creates distinct words whose high and low bytes both vary across scanlines and interlace passes.</summary>
    private static ushort[] Samples(int width, int height)
    {
        return Enumerable.Range(0, width * height)
            .Select(index => unchecked((ushort)(index * 997 + index / width * 257))).ToArray();
    }

    /// <summary>Compares literal words without asking another image decoder to establish the expected answer.</summary>
    private static void AssertWords(ushort[] values, byte[] decoded)
    {
        Assert.Equal(values.Length * 2, decoded.Length);
        for (var index = 0; index < values.Length; index++)
        {
            Assert.Equal(values[index], BinaryPrimitives.ReadUInt16LittleEndian(decoded.AsSpan(index * 2, 2)));
        }
    }

    /// <summary>Writes a two-pixel full-canvas APNG control with exact sequence and source timing.</summary>
    private static void FrameControl(Stream output, int sequence)
    {
        Span<byte> control = stackalloc byte[26];
        control.Clear();
        BinaryPrimitives.WriteInt32BigEndian(control, sequence);
        BinaryPrimitives.WriteInt32BigEndian(control[4..], 2);
        BinaryPrimitives.WriteInt32BigEndian(control[8..], 1);
        BinaryPrimitives.WriteUInt16BigEndian(control[20..], 1);
        BinaryPrimitives.WriteUInt16BigEndian(control[22..], 10);
        Chunk(output, "fcTL"u8, control);
    }

    /// <summary>Creates a Gray16 PNG from literal words independently of production decoding and image libraries.</summary>
    /// <param name="width">The positive width dividing the sample count.</param>
    /// <param name="values">Complete rows of original unsigned grayscale values.</param>
    /// <param name="transparent">The optional original tRNS sample.</param>
    /// <param name="filter">The filter used for each independently formed scanline.</param>
    /// <param name="interlaced">Whether the original words are encoded as the seven Adam7 passes.</param>
    /// <param name="split">The maximum compressed payload per IDAT chunk.</param>
    /// <returns>An encoded image whose samples are explicitly big-endian and whose CRCs are calculated locally.</returns>
    private static byte[] Encode(int width, ushort[] values, ushort? transparent, int filter = 0,
        bool interlaced = false, int split = int.MaxValue)
    {
        var height = values.Length / width;
        using var filtered = new MemoryStream();
        (int X, int Y, int Dx, int Dy)[] passes = interlaced
            ? [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)]
            : [(0, 0, 1, 1)];
        foreach (var pass in passes)
        {
            byte[] previous = [];
            for (var y = pass.Y; y < height && pass.X < width; y += pass.Dy)
            {
                using var raw = new MemoryStream();
                for (var x = pass.X; x < width; x += pass.Dx)
                {
                    raw.WriteByte((byte)(values[y * width + x] >> 8));
                    raw.WriteByte((byte)values[y * width + x]);
                }

                var row = raw.ToArray();
                filtered.WriteByte((byte)filter);
                for (var index = 0; index < row.Length; index++)
                {
                    var left = index >= 2 ? row[index - 2] : 0;
                    var above = previous.Length > index ? previous[index] : 0;
                    var diagonal = index >= 2 && previous.Length > index ? previous[index - 2] : 0;
                    var prediction = filter switch
                    {
                        1 => left,
                        2 => above,
                        3 => (left + above) / 2,
                        4 => PredictPaeth(left, above, diagonal),
                        _ => 0
                    };
                    filtered.WriteByte(unchecked((byte)(row[index] - prediction)));
                }

                previous = row;
            }
        }

        using var output = new MemoryStream();
        WriteHeader(output, width, height, interlaced);
        if (transparent is { } marker)
        {
            Span<byte> value = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(value, marker);
            Chunk(output, "tRNS"u8, value);
        }

        var compressed = Compress(filtered.ToArray());
        for (var offset = 0; offset < compressed.Length;)
        {
            var count = Math.Min(split, compressed.Length - offset);
            Chunk(output, "IDAT"u8, compressed.AsSpan(offset, count));
            offset += count;
        }

        Chunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    /// <summary>Selects the first closest candidate as an independent statement of the filter's tie rule.</summary>
    private static int PredictPaeth(int left, int above, int diagonal)
    {
        var estimate = left + above - diagonal;
        ReadOnlySpan<int> candidates = [left, above, diagonal];
        var selected = left;
        var distance = int.MaxValue;
        foreach (var candidate in candidates)
        {
            var candidateDistance = Math.Abs(candidate - estimate);
            if (candidateDistance >= distance)
            {
                continue;
            }

            selected = candidate;
            distance = candidateDistance;
        }

        return selected;
    }

    /// <summary>Writes only the original Gray16 signature and IHDR for the independent fixtures.</summary>
    private static void WriteHeader(Stream output, int width, int height, bool interlaced)
    {
        output.Write(PngSignature);
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 16;
        header[12] = interlaced ? (byte)1 : (byte)0;
        Chunk(output, "IHDR"u8, header);
    }

    /// <summary>Compresses literal filtered bytes using only the framework zlib stream.</summary>
    private static byte[] Compress(byte[] filtered)
    {
        using var output = new MemoryStream();
        using (var compressor = new ZLibStream(output, CompressionLevel.Optimal, true))
        {
            compressor.Write(filtered);
        }

        return output.ToArray();
    }

    /// <summary>Writes one complete PNG chunk and its independently calculated bitwise CRC.</summary>
    /// <param name="output">The encoded fixture destination.</param>
    /// <param name="type">The four ASCII type bytes.</param>
    /// <param name="payload">The exact unmodified chunk contents.</param>
    private static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
    {
        Span<byte> count = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(count, payload.Length);
        output.Write(count);
        output.Write(type);
        output.Write(payload);
        var crc = 0xffffffffu;
        foreach (var value in type)
        {
            crc = AddCrc(crc, value);
        }

        foreach (var value in payload)
        {
            crc = AddCrc(crc, value);
        }

        BinaryPrimitives.WriteUInt32BigEndian(count, crc ^ 0xffffffffu);
        output.Write(count);
    }

    /// <summary>Updates a fixture checksum by exactly eight polynomial steps without a production lookup table.</summary>
    /// <param name="crc">The running inverted CRC state.</param>
    /// <param name="value">The next encoded byte.</param>
    /// <returns>The running state after the supplied byte.</returns>
    private static uint AddCrc(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++)
        {
            crc = (crc & 1) != 0 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
        }

        return crc;
    }
}
