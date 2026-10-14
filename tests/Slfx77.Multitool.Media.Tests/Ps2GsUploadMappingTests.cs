// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks extracted PS2 upload-index mappings against bounded literal source checkpoints and ownership rules.</summary>
/// <remarks>
/// Checkpoints were traced from the pre-extraction NeversoftMultitool page/block and VRAM lane tables.
/// These tests establish source compatibility, not independent hardware or engine fidelity. They do
/// not reproduce the mapping algorithms or infer application eligibility from successful construction.
/// </remarks>
public sealed class Ps2GsUploadMappingTests
{
    private static readonly int[] ExpectedOdd8To32 = [0, 0, 0, 0, 1, 0, 0, 0, 0];
    private static readonly int[] ExpectedOdd4To32 = [0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly int[] ExpectedOdd4To16 = [0, -1, -1, -1, -1, -1, -1, -1, -1];

    /// <summary>Eight-bit page mappings retain byte-lane, block and final-row checkpoints across representative layouts.</summary>
    /// <param name="width">The source width in indexed pixels.</param>
    /// <param name="height">The source height in indexed pixels.</param>
    /// <param name="secondSource">The literal source byte index for upload byte one.</param>
    /// <param name="nextRowSource">The literal source byte index at the next upload row.</param>
    /// <param name="lastSource">The literal source byte index at the final upload position.</param>
    [Theory]
    [InlineData(32, 64, 68, 32, 2047)]
    [InlineData(128, 64, 260, 128, 8191)]
    [InlineData(256, 128, 516, 256, 32767)]
    public void Conv8To32RetainsLiteralCheckpoints(int width, int height, int secondSource, int nextRowSource, int lastSource)
    {
        var mapping = Ps2GsUploadMapping.BuildConv8To32Mapping(width, height);

        AssertPermutation(mapping, width * height);
        Assert.Equal(0, mapping[0]);
        Assert.Equal(secondSource, mapping[1]);
        Assert.Equal(8, mapping[2]);
        Assert.Equal(1, mapping[4]);
        Assert.Equal(2, mapping[8]);
        Assert.Equal(16, mapping[32]);
        Assert.Equal(nextRowSource, mapping[width * 2]);
        Assert.Equal(lastSource, mapping[^1]);
    }

    /// <summary>Four-bit page mappings retain nibble lanes and transposed block placement from subpage through full-page sizes.</summary>
    /// <param name="width">The source width in indexed pixels.</param>
    /// <param name="height">The source height in indexed pixels.</param>
    /// <param name="secondSource">The literal source nibble index for upload nibble one.</param>
    /// <param name="nextBlockSource">The literal source nibble index at upload nibble sixty-four.</param>
    /// <param name="nextRowSource">The literal source nibble index at the next upload row.</param>
    /// <param name="lastSource">The literal source nibble index at the final upload position.</param>
    [Theory]
    [InlineData(32, 32, 68, 512, 32, 1023)]
    [InlineData(64, 64, 132, 1024, 64, 4095)]
    [InlineData(128, 128, 260, 2048, 128, 16383)]
    public void Conv4To32RetainsLiteralCheckpoints(int width, int height, int secondSource, int nextBlockSource,
        int nextRowSource, int lastSource)
    {
        var mapping = Ps2GsUploadMapping.BuildConv4To32Mapping(width, height);

        AssertPermutation(mapping, width * height);
        Assert.Equal(0, mapping[0]);
        Assert.Equal(secondSource, mapping[1]);
        Assert.Equal(8, mapping[2]);
        Assert.Equal(16, mapping[4]);
        Assert.Equal(1, mapping[8]);
        Assert.Equal(nextBlockSource, mapping[64]);
        Assert.Equal(nextRowSource, mapping[height * 4]);
        Assert.Equal(lastSource, mapping[^1]);
    }

    /// <summary>Four-to-sixteen mappings retain halfword nibble lanes for small, tall and wide source layouts.</summary>
    /// <param name="width">The source width in indexed pixels.</param>
    /// <param name="height">The source height in indexed pixels.</param>
    /// <param name="secondSource">The literal source nibble index for upload nibble one.</param>
    /// <param name="nextRowSource">The literal source nibble index at the next upload row.</param>
    /// <param name="lastSource">The literal source nibble index at the final upload position.</param>
    [Theory]
    [InlineData(16, 16, 36, 16, 255)]
    [InlineData(32, 64, 68, 32, 2047)]
    [InlineData(128, 32, 260, 128, 4095)]
    public void Conv4To16RetainsLiteralCheckpoints(int width, int height, int secondSource, int nextRowSource, int lastSource)
    {
        var mapping = Ps2GsUploadMapping.BuildConv4To16Mapping(width, height);

        AssertPermutation(mapping, width * height);
        Assert.Equal(0, mapping[0]);
        Assert.Equal(secondSource, mapping[1]);
        Assert.Equal(8, mapping[2]);
        Assert.Equal(1, mapping[4]);
        Assert.Equal(2, mapping[8]);
        Assert.Equal(nextRowSource, mapping[width * 2]);
        Assert.Equal(lastSource, mapping[^1]);
    }

    /// <summary>Horizontal and vertical page transitions retain their distinct upload strides without losing source indices.</summary>
    [Fact]
    public void MultiplePagesRetainLiteralHorizontalAndVerticalOffsets()
    {
        var bytesToWords = Ps2GsUploadMapping.BuildConv8To32Mapping(256, 256);
        var nibblesToWords = Ps2GsUploadMapping.BuildConv4To32Mapping(256, 256);
        var nibblesToHalfwords = Ps2GsUploadMapping.BuildConv4To16Mapping(256, 256);

        AssertPermutation(bytesToWords, 65536);
        AssertPermutation(nibblesToWords, 65536);
        AssertPermutation(nibblesToHalfwords, 65536);
        Assert.Equal(128, bytesToWords[256]);
        Assert.Equal(16384, bytesToWords[16384]);
        Assert.Equal(65535, bytesToWords[^1]);
        Assert.Equal(128, nibblesToWords[512]);
        Assert.Equal(32768, nibblesToWords[32768]);
        Assert.Equal(65535, nibblesToWords[^1]);
        Assert.Equal(128, nibblesToHalfwords[256]);
        Assert.Equal(32768, nibblesToHalfwords[32768]);
        Assert.Equal(65535, nibblesToHalfwords[^1]);
    }

    /// <summary>Small odd dimensions expose original zero-filled page holes and minus-one VRAM holes without eligibility filtering.</summary>
    [Fact]
    public void OddDimensionsRetainDistinctUnwrittenSlotDefaults()
    {
        Assert.Equal(ExpectedOdd8To32, Ps2GsUploadMapping.BuildConv8To32Mapping(3, 3));
        Assert.Equal(ExpectedOdd4To32, Ps2GsUploadMapping.BuildConv4To32Mapping(3, 3));
        Assert.Equal(ExpectedOdd4To16, Ps2GsUploadMapping.BuildConv4To16Mapping(3, 3));
    }

    /// <summary>Every call returns an independently owned array, and caller mutation cannot change later results.</summary>
    /// <param name="inputBits">The selected indexed source bit depth.</param>
    /// <param name="uploadBits">The selected upload storage bit depth.</param>
    [Theory]
    [InlineData(8, 32)]
    [InlineData(4, 32)]
    [InlineData(4, 16)]
    public void CallsReturnFreshOwnedMappings(int inputBits, int uploadBits)
    {
        var first = BuildMapping(inputBits, uploadBits, 32, 32);
        var second = BuildMapping(inputBits, uploadBits, 32, 32);
        Assert.NotSame(first, second);
        Assert.Equal(first, second);

        first[0] = -123;
        var third = BuildMapping(inputBits, uploadBits, 32, 32);

        Assert.NotSame(first, third);
        Assert.NotSame(second, third);
        Assert.Equal(0, second[0]);
        Assert.Equal(second, third);
    }

    /// <summary>Zero-width and zero-height inputs preserve the donor's empty, separately owned output arrays.</summary>
    /// <param name="inputBits">The selected indexed source bit depth.</param>
    /// <param name="uploadBits">The selected upload storage bit depth.</param>
    [Theory]
    [InlineData(8, 32)]
    [InlineData(4, 32)]
    [InlineData(4, 16)]
    public void ZeroDimensionsRetainFreshEmptyMappings(int inputBits, int uploadBits)
    {
        var zeroWidth = BuildMapping(inputBits, uploadBits, 0, 16);
        var repeatedZeroWidth = BuildMapping(inputBits, uploadBits, 0, 16);
        var zeroHeight = BuildMapping(inputBits, uploadBits, 16, 0);

        Assert.Empty(zeroWidth);
        Assert.Empty(repeatedZeroWidth);
        Assert.Empty(zeroHeight);
        Assert.NotSame(zeroWidth, repeatedZeroWidth);
        Assert.NotSame(zeroWidth, zeroHeight);
    }

    /// <summary>A bounded negative array-length product retains the original allocation exception without added validation.</summary>
    /// <param name="inputBits">The selected indexed source bit depth.</param>
    /// <param name="uploadBits">The selected upload storage bit depth.</param>
    [Theory]
    [InlineData(8, 32)]
    [InlineData(4, 32)]
    [InlineData(4, 16)]
    public void NegativeUnitDimensionsRetainArrayLengthOverflow(int inputBits, int uploadBits)
    {
        Assert.Throws<OverflowException>(() => BuildMapping(inputBits, uploadBits, -1, 1));
        Assert.Throws<OverflowException>(() => BuildMapping(inputBits, uploadBits, 1, -1));
    }

    /// <summary>Checks that a selected complete layout visits each source index exactly once.</summary>
    /// <param name="mapping">The returned upload-position-to-source-index array.</param>
    /// <param name="expectedLength">The independently specified number of indexed pixels.</param>
    private static void AssertPermutation(int[] mapping, int expectedLength)
    {
        Assert.Equal(expectedLength, mapping.Length);
        var seen = new bool[expectedLength];
        foreach (var sourceIndex in mapping)
        {
            Assert.InRange(sourceIndex, 0, expectedLength - 1);
            Assert.False(seen[sourceIndex]);
            seen[sourceIndex] = true;
        }
    }

    /// <summary>Selects one public mapping kernel without reimplementing its index calculation.</summary>
    /// <param name="inputBits">The indexed source bit depth, four or eight.</param>
    /// <param name="uploadBits">The upload storage bit depth, sixteen or thirty-two.</param>
    /// <param name="width">The source width supplied unchanged to the kernel.</param>
    /// <param name="height">The source height supplied unchanged to the kernel.</param>
    /// <returns>The selected kernel's freshly owned mapping.</returns>
    /// <exception cref="ArgumentException">The test requests a conversion family outside the three public kernels.</exception>
    private static int[] BuildMapping(int inputBits, int uploadBits, int width, int height) =>
        (inputBits, uploadBits) switch
        {
            (8, 32) => Ps2GsUploadMapping.BuildConv8To32Mapping(width, height),
            (4, 32) => Ps2GsUploadMapping.BuildConv4To32Mapping(width, height),
            (4, 16) => Ps2GsUploadMapping.BuildConv4To16Mapping(width, height),
            _ => throw new ArgumentException("The test conversion family is unsupported.", nameof(uploadBits))
        };
}
