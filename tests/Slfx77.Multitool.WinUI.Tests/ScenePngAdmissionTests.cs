using System.Buffers.Binary;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Covers the hand-written PNG admission that runs before any Windows pixel decoding.</summary>
/// <remarks>
///     Admission is pure and portable, so these cases need no GPU, XAML or Windows imaging component.
///     They check framing, checksums and filtered-stream completeness only; admission never reconstructs pixels.
/// </remarks>
public sealed class ScenePngAdmissionTests
{
    private const long Budget = 64 * 1024 * 1024;

    /// <summary>Preserves the decoded RGBA sample width for every admitted source precision and color layout.</summary>
    /// <param name="width">Source pixel width.</param>
    /// <param name="height">Source pixel height.</param>
    /// <param name="color">PNG source color type.</param>
    /// <param name="depth">Bits in each source sample.</param>
    [Theory]
    [InlineData(1, 1, 6, 8)]
    [InlineData(4, 3, 6, 8)]
    [InlineData(2, 2, 2, 8)]
    [InlineData(5, 1, 0, 8)]
    [InlineData(3, 2, 4, 8)]
    [InlineData(5, 3, 0, 16)]
    [InlineData(2, 3, 2, 16)]
    [InlineData(3, 2, 4, 16)]
    [InlineData(4, 3, 6, 16)]
    public void AdmitsCompleteImagesWithTheirExactRetainedSize(int width, int height, int color, int depth)
    {
        var encoded = ScenePngBuilder.Image(width, height, color, depth);
        var result = ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None);
        Assert.Equal((uint)width, result.Width);
        Assert.Equal((uint)height, result.Height);
        Assert.Equal((long)width * height * (depth == 16 ? 8 : 4), result.Bytes);
    }

    /// <summary>A complete indexed-color PNG with its palette is admitted with the expected decoded RGBA byte budget.</summary>
    [Fact]
    public void AdmitsAPalettedImageWithItsPaletteChunk()
    {
        var encoded = ScenePngBuilder.Image(2, 2, 3, 8, [0, 0, 0]);
        var result = ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None);
        Assert.Equal(2u, result.Width);
        Assert.Equal(16L, result.Bytes);
    }

    /// <summary>A PNG fixture with a corrupted signature is rejected before image admission.</summary>
    [Fact]
    public void RejectsAForeignSignature()
    {
        var encoded = ScenePngBuilder.Image(1, 1);
        encoded[1] ^= 0xFF;
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None));
    }

    /// <summary>A changed IHDR checksum is rejected even when the image payload is otherwise complete.</summary>
    [Fact]
    public void RejectsACorruptChunkChecksum()
    {
        var encoded = ScenePngBuilder.Image(2, 2);
        // The IHDR CRC trails its 13-byte payload, which starts after the signature and length/type.
        encoded[8 + 4 + 4 + 13] ^= 0x01;
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None));
    }

    /// <summary>A PNG missing its final encoded bytes is rejected.</summary>
    [Fact]
    public void RejectsTruncatedEncodedBytes()
    {
        var encoded = ScenePngBuilder.Image(4, 4);
        Assert.Throws<InvalidDataException>(() =>
            ScenePngAdmission.Validate(encoded.AsMemory(0, encoded.Length - 6), Budget, CancellationToken.None));
    }

    /// <summary>A correctly framed PNG whose inflated data supplies fewer rows than IHDR declares is rejected.</summary>
    [Fact]
    public void RejectsFilteredDataShorterThanTheDeclaredImage()
    {
        // Declare four scanlines but supply the compressed bytes for one.
        var output = new List<byte>(ScenePngBuilder.Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), 2u);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 4u);
        header[8] = 8;
        header[9] = 6;
        ScenePngBuilder.Chunk(output, "IHDR", header);
        ScenePngBuilder.Chunk(output, "IDAT", ScenePngBuilder.Deflate(new byte[1 + 2 * 4]));
        ScenePngBuilder.Chunk(output, "IEND", []);
        Assert.Throws<InvalidDataException>(() =>
            ScenePngAdmission.Validate(output.ToArray(), Budget, CancellationToken.None));
    }

    /// <summary>A correctly framed PNG whose inflated data exceeds the declared image is rejected.</summary>
    [Fact]
    public void RejectsFilteredDataLongerThanTheDeclaredImage()
    {
        var output = new List<byte>(ScenePngBuilder.Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), 1u);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 1u);
        header[8] = 8;
        header[9] = 6;
        ScenePngBuilder.Chunk(output, "IHDR", header);
        ScenePngBuilder.Chunk(output, "IDAT", ScenePngBuilder.Deflate(new byte[(1 + 4) * 3]));
        ScenePngBuilder.Chunk(output, "IEND", []);
        Assert.Throws<InvalidDataException>(() =>
            ScenePngAdmission.Validate(output.ToArray(), Budget, CancellationToken.None));
    }

    /// <summary>Indexed samples never admit a sixteen-bit depth, even with an otherwise complete palette and data.</summary>
    [Fact]
    public void RejectsInvalidSixteenBitIndexedColor()
    {
        var encoded = ScenePngBuilder.Image(2, 2, 3, 16, [0, 0, 0]);
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None));
    }

    /// <summary>All sixteen-bit layouts require the full decoded RGBA16 allocation, including grayscale without alpha.</summary>
    /// <param name="color">One of the four legal sixteen-bit source color types.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void SixteenBitBudgetUsesExactDecodedRgbaSize(int color)
    {
        var encoded = ScenePngBuilder.Image(3, 2, color, 16);
        Assert.Equal(48L, ScenePngAdmission.Validate(encoded, 48, CancellationToken.None).Bytes);
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(encoded, 47, CancellationToken.None));
    }

    /// <summary>
    ///     Checks every sixteen-bit scanline filter and rejects truncation or extra inflated bytes for each channel
    ///     layout.
    /// </summary>
    /// <param name="color">Source color type.</param>
    /// <param name="rowBytes">Exact source bytes in a two-pixel row.</param>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(2, 12)]
    [InlineData(4, 8)]
    [InlineData(6, 16)]
    public void SixteenBitFilteredRowsRemainBoundedAndComplete(int color, int rowBytes)
    {
        // One row of each standard filter exercises the full sample width without reconstructing any pixels.
        var filtered = new byte[5 * (rowBytes + 1)];
        for (var row = 0; row < 5; row++)
        {
            filtered[row * (rowBytes + 1)] = (byte)row;
        }

        var valid = SixteenBitImage(2, 5, color, filtered);
        Assert.Equal(80L, ScenePngAdmission.Validate(valid, Budget, CancellationToken.None).Bytes);

        var shortRow = SixteenBitImage(2, 5, color, filtered.AsSpan(0, filtered.Length - 1));
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(shortRow, Budget, CancellationToken.None));
        var missingRow = SixteenBitImage(2, 5, color, filtered.AsSpan(0, 4 * (rowBytes + 1)));
        Assert.Throws<InvalidDataException>(() =>
            ScenePngAdmission.Validate(missingRow, Budget, CancellationToken.None));
        var extraData = SixteenBitImage(2, 5, color, [.. filtered, 0]);
        Assert.Throws<InvalidDataException>(() =>
            ScenePngAdmission.Validate(extraData, Budget, CancellationToken.None));
        filtered[4 * (rowBytes + 1)] = 5;
        var invalidFilter = SixteenBitImage(2, 5, color, filtered);
        Assert.Throws<InvalidDataException>(() =>
            ScenePngAdmission.Validate(invalidFilter, Budget, CancellationToken.None));
    }

    /// <summary>
    ///     Retains the exact grayscale/RGB transparency-key widths and disallows transparency chunks alongside explicit
    ///     alpha.
    /// </summary>
    /// <param name="color">Source PNG color type.</param>
    /// <param name="keyBytes">Bytes in the transparency chunk.</param>
    /// <param name="valid">Whether the source layout permits that transparency key.</param>
    [Theory]
    [InlineData(0, 2, true)]
    [InlineData(2, 6, true)]
    [InlineData(0, 1, false)]
    [InlineData(0, 3, false)]
    [InlineData(2, 4, false)]
    [InlineData(2, 7, false)]
    [InlineData(4, 2, false)]
    [InlineData(6, 6, false)]
    public void SixteenBitTransparencyUsesSourceSampleWidths(int color, int keyBytes, bool valid)
    {
        var channels = color switch
        {
            0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new ArgumentOutOfRangeException(nameof(color))
        };
        var encoded = SixteenBitImage(1, 1, color, new byte[1 + channels * 2], new byte[keyBytes]);
        if (valid)
        {
            Assert.Equal(8L, ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None).Bytes);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() =>
                ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None));
        }
    }

    /// <summary>Checks the nonempty Adam7 passes at sixteen-bit precision and rejects a truncated final pass.</summary>
    [Fact]
    public void SixteenBitAdam7RetainsSampleWidthsAndEmptyPasses()
    {
        // A 3x3 image has six reduced rows with widths 1, 1, 2, 1, 1, 3; passes two and three are empty.
        var filtered = new List<byte>();
        foreach (var rowWidth in new[] { 1, 1, 2, 1, 1, 3 })
        {
            filtered.Add(0);
            filtered.AddRange(new byte[rowWidth * 8]);
        }

        var encoded = SixteenBitImage(3, 3, 6, filtered.ToArray(), interlace: true);
        Assert.Equal(72L, ScenePngAdmission.Validate(encoded, 72, CancellationToken.None).Bytes);
        filtered.RemoveAt(filtered.Count - 1);
        var truncated = SixteenBitImage(3, 3, 6, filtered.ToArray(), interlace: true);
        Assert.Throws<InvalidDataException>(() =>
            ScenePngAdmission.Validate(truncated, Budget, CancellationToken.None));
    }

    /// <summary>An otherwise complete PNG containing an uninterpreted critical chunk is reported as unsupported.</summary>
    [Fact]
    public void RejectsAnUnknownCriticalChunk()
    {
        var output = new List<byte>(ScenePngBuilder.Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), 1u);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 1u);
        header[8] = 8;
        header[9] = 6;
        ScenePngBuilder.Chunk(output, "IHDR", header);
        // An uppercase first letter marks a critical chunk that admission cannot interpret.
        ScenePngBuilder.Chunk(output, "CRIT", [0]);
        ScenePngBuilder.Chunk(output, "IDAT", ScenePngBuilder.Deflate(new byte[1 + 4]));
        ScenePngBuilder.Chunk(output, "IEND", []);
        Assert.Throws<NotSupportedException>(() =>
            ScenePngAdmission.Validate(output.ToArray(), Budget, CancellationToken.None));
    }

    /// <summary>A valid PNG is rejected when its decoded allocation exceeds the remaining pixel budget.</summary>
    [Fact]
    public void RejectsAnImageExceedingTheRemainingPixelBudget()
    {
        var encoded = ScenePngBuilder.Image(8, 8);
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(encoded, 16, CancellationToken.None));
    }

    /// <summary>A negative remaining pixel budget is rejected as an invalid argument.</summary>
    [Fact]
    public void RejectsANegativeRemainingBudget()
    {
        var encoded = ScenePngBuilder.Image(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScenePngAdmission.Validate(encoded, -1, CancellationToken.None));
    }

    /// <summary>A pre-canceled token prevents admission of an otherwise valid PNG.</summary>
    [Fact]
    public void ObservesCancellationBeforeAdmittingAnImage()
    {
        var encoded = ScenePngBuilder.Image(4, 4);
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScenePngAdmission.Validate(encoded, Budget, source.Token));
    }

    /// <summary>Creates a fully framed and checksummed sixteen-bit fixture with caller-selected filtered data.</summary>
    /// <param name="width">Declared source width.</param>
    /// <param name="height">Declared source height.</param>
    /// <param name="color">PNG source color type.</param>
    /// <param name="filtered">Uncompressed filtered bytes, including any intentional malformed row.</param>
    /// <param name="transparency">Optional exact transparency-key payload.</param>
    /// <param name="interlace">Whether the filtered bytes describe Adam7 passes.</param>
    /// <returns>Encoded fixture whose container is valid independently of its filtered data.</returns>
    private static byte[] SixteenBitImage(int width, int height, int color, ReadOnlySpan<byte> filtered,
        byte[]? transparency = null, bool interlace = false)
    {
        var output = new List<byte>(ScenePngBuilder.Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = 16;
        header[9] = (byte)color;
        header[12] = interlace ? (byte)1 : (byte)0;
        ScenePngBuilder.Chunk(output, "IHDR", header);
        if (transparency is not null)
        {
            ScenePngBuilder.Chunk(output, "tRNS", transparency);
        }

        ScenePngBuilder.Chunk(output, "IDAT", ScenePngBuilder.Deflate(filtered));
        ScenePngBuilder.Chunk(output, "IEND", []);
        return [.. output];
    }
}
