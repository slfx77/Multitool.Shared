using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks literal packed-pixel layouts, normalized rounding, borrowed storage and bounded admission.</summary>
public sealed class PackedPixelDecoderTests
{
    private static readonly int[] RedOnlyShifts = [0, 8, 8, 8];
    private static readonly int[] RedOnlyBits = [8, 0, 0, 0];
    private static readonly byte[] RedSource = [255];
    private static readonly byte[] OpaqueRed = [255, 0, 0, 255];

    /// <summary>RGB565 fields use nearest integer normalization, including a value that differs from bit replication.</summary>
    [Fact]
    public void Rgb565NormalizesEndpointsAndIntermediateValues()
    {
        var source = Convert.FromHexString("00F8E0071F0063181084");
        int[] shifts = [11, 5, 0, 16];
        int[] bits = [5, 6, 5, 0];
        var image = PackedPixelDecoder.Decode(source, 5, 1, 10, 2, shifts, bits,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertImage(image, 5, 1, "FF0000FF00FF00FF0000FFFF190C19FF848284FF");
        Assert.Equal(Convert.FromHexString("00F8E0071F0063181084"), source);
    }

    /// <summary>ARGB4444 expands explicit alpha without premultiplication and skips padding in every source row.</summary>
    [Fact]
    public void PaddedArgb4444PreservesStraightAlphaAndRowOrder()
    {
        var source = Convert.FromHexString("21F84307DEADBADC0F10BEEF");
        int[] shifts = [8, 4, 0, 12];
        int[] bits = [4, 4, 4, 4];
        var image = PackedPixelDecoder.Decode(source, 2, 2, 6, 2, shifts, bits,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertImage(image, 2, 2, "882211FF77443300CCBBAADD0000FF11");
    }

    /// <summary>A three-byte little-endian BGR layout supplies opaque alpha when its alpha field is absent.</summary>
    [Fact]
    public void Bgr888UsesOpaqueMissingAlpha()
    {
        var source = Convert.FromHexString("102030FECA80");
        int[] shifts = [16, 8, 0, 24];
        int[] bits = [8, 8, 8, 0];
        var image = PackedPixelDecoder.Decode(source, 2, 1, 6, 3, shifts, bits,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertImage(image, 2, 1, "302010FF80CAFEFF");
    }

    /// <summary>Two full-width fields retain unsigned values and rounding while absent fields may start at bit 64.</summary>
    [Fact]
    public void EightBytePixelsSupportTwo32BitFieldsAndBoundaryEmptyFields()
    {
        var source = Convert.FromHexString("00000080FFFFFF7FFFFFFFFF0100000001010101FEFEFEFE");
        int[] shifts = [0, 32, 64, 64];
        int[] bits = [32, 32, 0, 0];
        var image = PackedPixelDecoder.Decode(source, 3, 1, 24, 8, shifts, bits,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertImage(image, 3, 1, "807F00FFFF0000FF01FE00FF");
    }

    /// <summary>All supported storage widths consume unused high bytes without changing a declared low-byte channel.</summary>
    /// <param name="bytesPerPixel">The supported storage width from one through eight bytes.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void StorageWidthsRespectMissingChannelDefaults(int bytesPerPixel)
    {
        var source = Convert.FromHexString("8032547698BADCFE")[..bytesPerPixel];
        var boundary = bytesPerPixel * 8;
        int[] shifts = [0, boundary, boundary, boundary];
        var image = PackedPixelDecoder.Decode(source, 1, 1, bytesPerPixel, bytesPerPixel, shifts, RedOnlyBits,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertImage(image, 1, 1, "800000FF");
    }

    /// <summary>Fields may overlap, and unused layout entries after RGBA do not affect validation or pixel conversion.</summary>
    [Fact]
    public void OverlappingFieldsIgnoreEntriesAfterRgba()
    {
        var source = Convert.FromHexString("7F");
        int[] shifts = [0, 0, 0, 0, int.MinValue];
        int[] bits = [8, 8, 8, 8, int.MaxValue];
        var image = PackedPixelDecoder.Decode(source, 1, 1, 1, 1, shifts, bits,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertImage(image, 1, 1, "7F7F7F7F");
    }

    /// <summary>A layout containing no channel fields produces black with opaque alpha without interpreting storage bits.</summary>
    [Fact]
    public void MissingEveryChannelProducesOpaqueBlack()
    {
        int[] shifts = [8, 8, 8, 8];
        int[] bits = [0, 0, 0, 0];
        var image = PackedPixelDecoder.Decode(RedSource, 1, 1, 1, 1, shifts, bits,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertImage(image, 1, 1, "000000FF");
    }

    /// <summary>Decoding never changes borrowed input and each result owns storage independent of input and other results.</summary>
    [Fact]
    public void ResultsDoNotAliasInputOrAnotherDecode()
    {
        var source = RedSource.ToArray();
        var token = TestContext.Current.CancellationToken;
        var first = PackedPixelDecoder.Decode(source, 1, 1, 1, 1, RedOnlyShifts, RedOnlyBits, cancellationToken: token);
        var second =
            PackedPixelDecoder.Decode(source, 1, 1, 1, 1, RedOnlyShifts, RedOnlyBits, cancellationToken: token);
        Assert.Equal(RedSource, source);
        Assert.False(first.Pixels.Equals(second.Pixels));
        source[0] = 0;
        Assert.Equal(OpaqueRed, first.Pixels.ToArray());
        Assert.Equal(OpaqueRed, second.Pixels.ToArray());
    }

    /// <summary>Dimensions must be positive before any decoded image can be admitted.</summary>
    /// <param name="width">A valid or nonpositive image width.</param>
    /// <param name="height">A valid or nonpositive image height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void NonpositiveDimensionsAreRejected(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PackedPixelDecoder.Decode(RedSource, width, height,
            1, 1, RedOnlyShifts, RedOnlyBits, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown storage widths cannot be interpreted as a default packed-pixel layout.</summary>
    /// <param name="bytesPerPixel">A value outside the supported one-to-eight-byte range.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(int.MaxValue)]
    public void UnsupportedStorageWidthsAreRejected(int bytesPerPixel)
    {
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode(RedSource, 1, 1,
            1, bytesPerPixel, RedOnlyShifts, RedOnlyBits, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Both layout arrays must describe all four channels, even when some channels have zero width.</summary>
    /// <param name="length">A layout span shorter than RGBA.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ShortLayoutSpansAreRejected(int length)
    {
        var shortLayout = new int[length];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => PackedPixelDecoder.Decode(RedSource, 1, 1,
            1, 1, shortLayout, RedOnlyBits, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => PackedPixelDecoder.Decode(RedSource, 1, 1,
            1, 1, RedOnlyShifts, shortLayout, cancellationToken: token));
    }

    /// <summary>Negative fields, widths above 32 and fields extending past storage are rejected before decoding.</summary>
    /// <param name="bytesPerPixel">The declared storage width.</param>
    /// <param name="shift">The malformed first-channel offset.</param>
    /// <param name="width">The malformed first-channel bit count.</param>
    [Theory]
    [InlineData(1, -1, 0)]
    [InlineData(1, 0, -1)]
    [InlineData(1, 1, 8)]
    [InlineData(1, 0, 9)]
    [InlineData(1, 9, 0)]
    [InlineData(8, 0, 33)]
    [InlineData(8, 33, 32)]
    [InlineData(8, 64, 1)]
    [InlineData(8, 65, 0)]
    [InlineData(8, int.MaxValue, 1)]
    public void MalformedFieldsAreRejected(int bytesPerPixel, int shift, int width)
    {
        var source = new byte[bytesPerPixel];
        int[] shifts = [shift, 0, 0, 0];
        int[] bits = [width, 0, 0, 0];
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode(source, 1, 1,
            bytesPerPixel, bytesPerPixel, shifts, bits, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Source rows must hold every declared pixel and cannot use a negative or zero stride.</summary>
    /// <param name="stride">A source stride shorter than the two required one-byte pixels.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void ShortOrNonpositiveStrideIsRejected(int stride)
    {
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode(RedSource, 2, 1,
            stride, 1, RedOnlyShifts, RedOnlyBits, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The entire declared row extent is required, including the last row's padding, and trailing bytes are rejected.</summary>
    /// <param name="payloadLength">A length other than the exact two padded rows' six bytes.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    public void PayloadMustExactlyIncludeAllRowPadding(int payloadLength)
    {
        var source = new byte[payloadLength];
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode(source, 1, 2,
            3, 1, RedOnlyShifts, RedOnlyBits, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Output budgets are positive and include exactly the four required normalized pixel bytes.</summary>
    [Fact]
    public void DecodedBudgetIsPositiveAndInclusive()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() => PackedPixelDecoder.Decode(RedSource, 1, 1,
            1, 1, RedOnlyShifts, RedOnlyBits, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => PackedPixelDecoder.Decode(RedSource, 1, 1,
            1, 1, RedOnlyShifts, RedOnlyBits, -1, token));
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode(RedSource, 1, 1,
            1, 1, RedOnlyShifts, RedOnlyBits, 3, token));
        var image = PackedPixelDecoder.Decode(RedSource, 1, 1, 1, 1, RedOnlyShifts, RedOnlyBits, 4, token);
        AssertImage(image, 1, 1, "FF0000FF");
    }

    /// <summary>Managed output limits and large source extents are checked without requiring large test allocations.</summary>
    [Fact]
    public void HugeExtentsAreRejectedWithoutAllocatingPayloads()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode([], Array.MaxLength / 4 + 1, 1,
            int.MaxValue, 1, RedOnlyShifts, RedOnlyBits, long.MaxValue, token));
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode([], int.MaxValue, int.MaxValue,
            int.MaxValue, 1, RedOnlyShifts, RedOnlyBits, long.MaxValue, token));
        Assert.Throws<InvalidDataException>(() => PackedPixelDecoder.Decode([], 1, 2,
            int.MaxValue, 1, RedOnlyShifts, RedOnlyBits, long.MaxValue, token));
    }

    /// <summary>Pre-cancellation preserves the supplied token and takes precedence over malformed arguments.</summary>
    [Fact]
    public void PreCanceledDecodeStopsBeforeAdmission()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() => PackedPixelDecoder.Decode(RedSource, 1, 1,
            1, 1, RedOnlyShifts, RedOnlyBits, cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => PackedPixelDecoder.Decode([], 0, 0,
            -1, 0, [], [], 0, cancellation.Token));
        Assert.Equal((byte)255, RedSource[0]);
    }

    /// <summary>Compares normalized dimensions and all RGBA bytes against independently authored literal output.</summary>
    /// <param name="image">The decoded image under test.</param>
    /// <param name="width">The expected image width.</param>
    /// <param name="height">The expected image height.</param>
    /// <param name="expectedHex">The complete expected top-left-origin RGBA bytes.</param>
    private static void AssertImage(DecodedImage image, int width, int height, string expectedHex)
    {
        Assert.Equal((width, height), (image.Width, image.Height));
        Assert.Equal(Convert.FromHexString(expectedHex), image.Pixels.ToArray());
    }
}
