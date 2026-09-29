using System.Buffers.Binary;
using System.IO.Compression;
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
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllSixteenBitValuesSurviveWithoutColorConversion(bool transparency)
    {
        var values = Enumerable.Range(0, 65536).Select(static value => (ushort)value).ToArray();
        var encoded = Encode(256, values, transparency ? 32768 : null);
        var original = encoded.ToArray();
        var decoded = PngGray16Decoder.Decode(encoded, 256, 256, TestContext.Current.CancellationToken);
        Assert.Equal(65536 * 2, decoded.Length);
        for (var index = 0; index < values.Length; index++)
            Assert.Equal(values[index], BinaryPrimitives.ReadUInt16LittleEndian(decoded.AsSpan(index * 2, 2)));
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

    /// <summary>Creates a filter-zero grayscale16 PNG independently of the ImageSharp encoder and decoder.</summary>
    /// <param name="width">The positive width dividing the sample count.</param>
    /// <param name="values">Complete rows of original unsigned grayscale values.</param>
    /// <param name="transparent">The optional original tRNS sample.</param>
    /// <returns>An encoded image whose samples are explicitly big-endian and whose CRCs are calculated locally.</returns>
    private static byte[] Encode(int width, ushort[] values, ushort? transparent)
    {
        var height = values.Length / width;
        var rowBytes = width * 2 + 1;
        var filtered = new byte[rowBytes * height];
        for (var index = 0; index < values.Length; index++)
            BinaryPrimitives.WriteUInt16BigEndian(filtered.AsSpan(index / width * rowBytes + 1 + index % width * 2, 2),
                values[index]);
        using var output = new MemoryStream();
        output.Write(PngSignature);
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 16;
        Chunk(output, "IHDR"u8, header);
        if (transparent is { } marker)
        {
            Span<byte> value = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(value, marker);
            Chunk(output, "tRNS"u8, value);
        }

        using var compressed = new MemoryStream();
        using (var compressor = new ZLibStream(compressed, CompressionLevel.Optimal, true))
            compressor.Write(filtered);
        Chunk(output, "IDAT"u8, compressed.ToArray());
        Chunk(output, "IEND"u8, []);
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
        foreach (var value in type) crc = AddCrc(crc, value);
        foreach (var value in payload) crc = AddCrc(crc, value);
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
        for (var bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
        return crc;
    }
}
