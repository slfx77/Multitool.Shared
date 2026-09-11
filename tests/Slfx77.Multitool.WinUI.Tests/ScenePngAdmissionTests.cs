using System.Buffers.Binary;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Covers the hand-written PNG admission that runs before any Windows pixel decoding.</summary>
/// <remarks>Admission is pure and portable, so these cases need no GPU, XAML or Windows imaging component.
/// They check framing, checksums and filtered-stream completeness only; admission never reconstructs pixels.</remarks>
public sealed class ScenePngAdmissionTests
{
    private const long Budget = 64 * 1024 * 1024;

    [Theory]
    [InlineData(1, 1, 6, 8)]
    [InlineData(4, 3, 6, 8)]
    [InlineData(2, 2, 2, 8)]
    [InlineData(5, 1, 0, 8)]
    [InlineData(3, 2, 4, 8)]
    public void AdmitsCompleteImagesWithTheirExactRetainedSize(int width, int height, int color, int depth)
    {
        var encoded = ScenePngBuilder.Image(width, height, color, depth);
        var result = ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None);
        Assert.Equal((uint)width, result.Width);
        Assert.Equal((uint)height, result.Height);
        Assert.Equal((long)width * height * 4, result.Bytes);
    }

    [Fact]
    public void AdmitsAPalettedImageWithItsPaletteChunk()
    {
        var encoded = ScenePngBuilder.Image(2, 2, color: 3, depth: 8, palette: [0, 0, 0]);
        var result = ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None);
        Assert.Equal(2u, result.Width);
        Assert.Equal(16L, result.Bytes);
    }

    [Fact]
    public void RejectsAForeignSignature()
    {
        var encoded = ScenePngBuilder.Image(1, 1);
        encoded[1] ^= 0xFF;
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None));
    }

    [Fact]
    public void RejectsACorruptChunkChecksum()
    {
        var encoded = ScenePngBuilder.Image(2, 2);
        // The IHDR CRC trails its 13-byte payload, which starts after the signature and length/type.
        encoded[8 + 4 + 4 + 13] ^= 0x01;
        Assert.Throws<InvalidDataException>(() => ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None));
    }

    [Fact]
    public void RejectsTruncatedEncodedBytes()
    {
        var encoded = ScenePngBuilder.Image(4, 4);
        Assert.Throws<InvalidDataException>(
            () => ScenePngAdmission.Validate(encoded.AsMemory(0, encoded.Length - 6), Budget, CancellationToken.None));
    }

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
        ScenePngBuilder.Chunk(output, "IDAT", ScenePngBuilder.Deflate(new byte[1 + (2 * 4)]));
        ScenePngBuilder.Chunk(output, "IEND", []);
        Assert.Throws<InvalidDataException>(
            () => ScenePngAdmission.Validate(output.ToArray(), Budget, CancellationToken.None));
    }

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
        Assert.Throws<InvalidDataException>(
            () => ScenePngAdmission.Validate(output.ToArray(), Budget, CancellationToken.None));
    }

    [Fact]
    public void RejectsAuthoredSixteenBitPrecisionAsAnUnmetNativeCapability()
    {
        var encoded = ScenePngBuilder.Image(2, 2, color: 6, depth: 16);
        Assert.Throws<NotSupportedException>(
            () => ScenePngAdmission.Validate(encoded, Budget, CancellationToken.None));
    }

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
        Assert.Throws<NotSupportedException>(
            () => ScenePngAdmission.Validate(output.ToArray(), Budget, CancellationToken.None));
    }

    [Fact]
    public void RejectsAnImageExceedingTheRemainingPixelBudget()
    {
        var encoded = ScenePngBuilder.Image(8, 8);
        Assert.Throws<InvalidDataException>(
            () => ScenePngAdmission.Validate(encoded, 16, CancellationToken.None));
    }

    [Fact]
    public void RejectsANegativeRemainingBudget()
    {
        var encoded = ScenePngBuilder.Image(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ScenePngAdmission.Validate(encoded, -1, CancellationToken.None));
    }

    [Fact]
    public void ObservesCancellationBeforeAdmittingAnImage()
    {
        var encoded = ScenePngBuilder.Image(4, 4);
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScenePngAdmission.Validate(encoded, Budget, source.Token));
    }
}
