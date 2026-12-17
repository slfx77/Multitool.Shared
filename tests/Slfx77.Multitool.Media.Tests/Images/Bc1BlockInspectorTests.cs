using System.Buffers.Binary;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks encoded BC1 transparency against independently chosen endpoints, selectors and partial image extents.</summary>
public sealed class Bc1BlockInspectorTests
{
    /// <summary>Only little-endian endpoint ordering that permits a transparent palette entry can admit selector three.</summary>
    /// <param name="color0">The first RGB565 endpoint, before little-endian storage.</param>
    /// <param name="color1">The second RGB565 endpoint, before little-endian storage.</param>
    /// <param name="expected">Whether selector three is transparent under standard BC1 interpretation.</param>
    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(1, 1, true)]
    [InlineData(1, 0, false)]
    [InlineData(0x00ff, 0xff00, true)]
    [InlineData(0xff00, 0x00ff, false)]
    public void EndpointOrderingAndEqualityControlTransparency(int color0, int color1, bool expected)
    {
        var block = Block((ushort)color0, (ushort)color1, uint.MaxValue);
        var original = block.ToArray();

        Assert.Equal(expected, Bc1BlockInspector.UsesTransparency(block, 4, 4, TestContext.Current.CancellationToken));
        Assert.Equal(original, block);
    }

    /// <summary>A three-color block stays opaque when no in-bounds selector names the transparent entry.</summary>
    /// <param name="equalEndpoints">Whether both endpoints are identical rather than increasing.</param>
    /// <param name="selectors">One repeated nontransparent two-bit selector across every texel.</param>
    [Theory]
    [InlineData(false, 0x00000000u)]
    [InlineData(false, 0x55555555u)]
    [InlineData(false, 0xaaaaaaaau)]
    [InlineData(true, 0x00000000u)]
    [InlineData(true, 0x55555555u)]
    [InlineData(true, 0xaaaaaaaau)]
    public void TransparentPaletteWithoutAUsedTransparentSelectorRemainsOpaque(bool equalEndpoints, uint selectors)
    {
        var block = Block(0, equalEndpoints ? (ushort)0 : (ushort)1, selectors);

        Assert.False(Bc1BlockInspector.UsesTransparency(block, 4, 4, TestContext.Current.CancellationToken));
    }

    /// <summary>Every row-major two-bit selector is inspected, including the most significant stored pair.</summary>
    /// <param name="texel">The sole transparent texel index in a complete four-by-four block.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    public void InspectsEverySelectorPosition(int texel)
    {
        var block = Block(0, 1, 3u << (texel * 2));

        Assert.True(Bc1BlockInspector.UsesTransparency(block, 4, 4, TestContext.Current.CancellationToken));
    }

    /// <summary>Partial edge blocks admit only actual texels and ignore encoded padding to the right or below the image.</summary>
    /// <param name="width">The actual image width within one complete stored block.</param>
    /// <param name="height">The actual image height within one complete stored block.</param>
    /// <param name="texel">The sole transparent row-major selector in the stored block.</param>
    /// <param name="expected">Whether that selector falls inside the declared image.</param>
    [Theory]
    [InlineData(1, 4, 1, false)]
    [InlineData(3, 4, 3, false)]
    [InlineData(4, 1, 4, false)]
    [InlineData(4, 3, 12, false)]
    [InlineData(3, 3, 15, false)]
    [InlineData(1, 1, 0, true)]
    [InlineData(3, 3, 10, true)]
    [InlineData(1, 4, 12, true)]
    [InlineData(4, 1, 3, true)]
    public void IgnoresPaddingAndRecognizesActualPartialBlockTexels(int width, int height, int texel, bool expected)
    {
        var block = Block(0, 1, 3u << (texel * 2));

        Assert.Equal(expected,
            Bc1BlockInspector.UsesTransparency(block, width, height, TestContext.Current.CancellationToken));
    }

    /// <summary>Stored block stride and row-major placement correctly reach later blocks and partial final rows.</summary>
    /// <param name="width">The complete image width.</param>
    /// <param name="height">The complete image height.</param>
    /// <param name="blockIndex">The only block containing selector three.</param>
    /// <param name="texel">The transparent selector's local row-major index.</param>
    /// <param name="expected">Whether the selector names an actual texel of the full image.</param>
    [Theory]
    [InlineData(8, 4, 1, 15, true)]
    [InlineData(5, 4, 1, 12, true)]
    [InlineData(5, 4, 1, 13, false)]
    [InlineData(4, 8, 1, 15, true)]
    [InlineData(4, 5, 1, 3, true)]
    [InlineData(4, 5, 1, 4, false)]
    [InlineData(5, 5, 3, 0, true)]
    [InlineData(5, 5, 3, 1, false)]
    [InlineData(5, 5, 3, 4, false)]
    public void FindsLaterBlocksAndHonorsTheirImageCoordinates(int width, int height, int blockIndex, int texel,
        bool expected)
    {
        var blockCount = (width + 3) / 4 * ((height + 3) / 4);
        var source = new byte[blockCount * 8];
        Block(0, 1, 3u << (texel * 2)).CopyTo(source, blockIndex * 8);

        Assert.Equal(expected,
            Bc1BlockInspector.UsesTransparency(source, width, height, TestContext.Current.CancellationToken));
    }

    /// <summary>Required extent validation completes before a transparent prefix can cause an early successful return.</summary>
    /// <param name="length">A short, long or empty encoded extent for a four-by-four image.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(16)]
    public void RejectsIncompleteOrTrailingStorageBeforeScanning(int length)
    {
        var source = new byte[length];
        if (length >= 8)
        {
            Block(0, 1, uint.MaxValue).CopyTo(source, 0);
        }

        Assert.Throws<InvalidDataException>(() => Bc1BlockInspector.UsesTransparency(source, 4, 4,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Complete partial-edge storage is required even when every supplied prefix block appears opaque.</summary>
    [Fact]
    public void RequiresEveryBlockOfBothPartialDimensions()
    {
        Assert.Throws<InvalidDataException>(() => Bc1BlockInspector.UsesTransparency(new byte[24], 5, 5,
            TestContext.Current.CancellationToken));
        Assert.False(Bc1BlockInspector.UsesTransparency(new byte[32], 5, 5, TestContext.Current.CancellationToken));
    }

    /// <summary>Dimension guards reject invalid input before calculating block placement or inspecting bytes.</summary>
    /// <param name="width">An invalid width or a valid width paired with an invalid height.</param>
    /// <param name="height">An invalid height or a valid height paired with an invalid width.</param>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(4, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void RejectsNonpositiveDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc1BlockInspector.UsesTransparency([], width, height,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Huge dimensions use long encoded-size arithmetic and fail exact admission without allocating an image.</summary>
    [Fact]
    public void RejectsUnrepresentableEncodedExtentWithoutIntegerWraparound()
    {
        Assert.Throws<InvalidDataException>(() => Bc1BlockInspector.UsesTransparency([], int.MaxValue, 1,
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => Bc1BlockInspector.UsesTransparency([], int.MaxValue, int.MaxValue,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation wins before byte admission and before returning a transparent first block.</summary>
    [Fact]
    public void PreCanceledInspectionReturnsNoClassification()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var source = Block(0, 1, uint.MaxValue);

        Assert.Throws<OperationCanceledException>(() =>
            Bc1BlockInspector.UsesTransparency(source, 4, 4, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            Bc1BlockInspector.UsesTransparency([], 0, 0, cancellation.Token));
    }

    /// <summary>
    ///     Selected numerical blocks agree with existing standard BC1 alpha behavior while inspection itself never
    ///     decodes pixels.
    /// </summary>
    /// <param name="width">The bounded fixture width within one stored block.</param>
    /// <param name="height">The bounded fixture height within one stored block.</param>
    /// <param name="selectors">The literal stored selector word.</param>
    [Theory]
    [InlineData(4, 4, 0x80000000u)]
    [InlineData(4, 4, 0xc0000000u)]
    [InlineData(3, 3, 0x00300000u)]
    [InlineData(3, 3, 0xc0000000u)]
    public void ClassificationMatchesExistingBc1AlphaSemantics(int width, int height, uint selectors)
    {
        var source = Block(0x001f, 0xf800, selectors);
        var decoded = S3tcDecoder.Decode(source, width, height, S3tcFormat.Bc1PunchThroughAlpha,
            cancellationToken: TestContext.Current.CancellationToken);
        var hasTransparentPixel = false;
        for (var index = 3; index < decoded.Pixels.Length; index += 4)
        {
            hasTransparentPixel |= decoded.Pixels.Span[index] == 0;
        }

        Assert.Equal(hasTransparentPixel, Bc1BlockInspector.UsesTransparency(source, width, height,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Stores one independently chosen BC1 block using its explicit little-endian endpoint and selector layout.</summary>
    /// <param name="color0">The first RGB565 endpoint.</param>
    /// <param name="color1">The second RGB565 endpoint.</param>
    /// <param name="selectors">Sixteen row-major two-bit selectors, starting in the least significant bits.</param>
    /// <returns>Eight newly allocated fixture bytes; no production pixel encoding is used.</returns>
    private static byte[] Block(ushort color0, ushort color1, uint selectors)
    {
        var bytes = new byte[8];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, color0);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), color1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), selectors);
        return bytes;
    }
}
