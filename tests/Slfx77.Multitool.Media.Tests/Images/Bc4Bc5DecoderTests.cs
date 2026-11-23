using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks unsigned BC4/BC5 palettes, raw channel meaning, exact extents and bounded independent pixel ownership.</summary>
public sealed class Bc4Bc5DecoderTests
{
    /// <summary>Literal selectors zero through seven exercise descending, increasing, equal and floor-rounded palettes.</summary>
    /// <param name="endpointsHex">The two stored unsigned endpoints.</param>
    /// <param name="paletteHex">The eight independently calculated byte values in selector order.</param>
    [Theory]
    [InlineData("E70E", "E70EC8A98A6B4C2D")]
    [InlineData("12DB", "12DB3A628AB200FF")]
    [InlineData("4D4D", "4D4D4D4D4D4D00FF")]
    [InlineData("FF00", "FF00DAB6916D4824")]
    public void Bc4DecodesAllUnsignedPaletteEntriesWithIntegerInterpolation(string endpointsHex, string paletteHex)
    {
        var source = Convert.FromHexString(endpointsHex + "88C6FA88C6FA");
        var original = source.ToArray();
        var palette = Convert.FromHexString(paletteHex);

        var image = Bc4Bc5Decoder.Decode(source, 4, 4, Bc4Bc5Format.Bc4Unorm,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertRawChannels(image, 4, 4, [.. palette, .. palette], new byte[16]);
        Assert.Equal(original, source);
    }

    /// <summary>
    ///     Red and green use distinct endpoint palettes and independently packed selector words without exchanging
    ///     channels.
    /// </summary>
    [Fact]
    public void Bc5KeepsIndependentRedAndGreenPaletteAndSelectorState()
    {
        var source = Convert.FromHexString("E70E88C6FA88C6FA12DB773905773905");
        var original = source.ToArray();
        var red = Convert.FromHexString("E70EC8A98A6B4C2D");
        var green = Convert.FromHexString("FF00B28A623ADB12");

        var image = Bc4Bc5Decoder.Decode(source, 4, 4, Bc4Bc5Format.Bc5Unorm,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertRawChannels(image, 4, 4, [.. red, .. red], [.. green, .. green]);
        Assert.Equal(original, source);
    }

    /// <summary>Raw channels stay raw: red is not grayscale or alpha, and BC5 does not reconstruct a normal's blue component.</summary>
    /// <param name="format">The explicit unsigned format.</param>
    /// <param name="sourceHex">One or two constant-128 channel blocks.</param>
    /// <param name="green">The expected stored green channel, zero for BC4.</param>
    [Theory]
    [InlineData(Bc4Bc5Format.Bc4Unorm, "8080000000000000", 0)]
    [InlineData(Bc4Bc5Format.Bc5Unorm, "80800000000000008080000000000000", 128)]
    public void DecodeDoesNotApplyNormalOrSpecularInterpretation(Bc4Bc5Format format, string sourceHex, byte green)
    {
        var image = Bc4Bc5Decoder.Decode(Convert.FromHexString(sourceHex), 1, 1, format,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertRawChannels(image, 1, 1, [128], [green]);
    }

    /// <summary>Four complete stored blocks produce the correct five-by-five image with no right or bottom padding pixels.</summary>
    /// <param name="format">The explicit format determining one or two channels per block.</param>
    [Theory]
    [InlineData(Bc4Bc5Format.Bc4Unorm)]
    [InlineData(Bc4Bc5Format.Bc5Unorm)]
    public void MultipleBlocksAndPartialEdgesPreserveRowMajorPlacement(Bc4Bc5Format format)
    {
        var source = new List<byte>();
        source.AddRange(Convert.FromHexString("0101000000000000"));
        if (format == Bc4Bc5Format.Bc5Unorm)
        {
            source.AddRange(Convert.FromHexString("0B0B000000000000"));
        }

        source.AddRange(Convert.FromHexString("0202000000000000"));
        if (format == Bc4Bc5Format.Bc5Unorm)
        {
            source.AddRange(Convert.FromHexString("0C0C000000000000"));
        }

        source.AddRange(Convert.FromHexString("0303000000000000"));
        if (format == Bc4Bc5Format.Bc5Unorm)
        {
            source.AddRange(Convert.FromHexString("0D0D000000000000"));
        }

        source.AddRange(Convert.FromHexString("0404000000000000"));
        if (format == Bc4Bc5Format.Bc5Unorm)
        {
            source.AddRange(Convert.FromHexString("0E0E000000000000"));
        }

        byte[] red = [1, 1, 1, 1, 2, 1, 1, 1, 1, 2, 1, 1, 1, 1, 2, 1, 1, 1, 1, 2, 3, 3, 3, 3, 4];
        var green = format == Bc4Bc5Format.Bc5Unorm
            ? [11, 11, 11, 11, 12, 11, 11, 11, 11, 12, 11, 11, 11, 11, 12, 11, 11, 11, 11, 12, 13, 13, 13, 13, 14]
            : new byte[25];

        var image = Bc4Bc5Decoder.Decode(source.ToArray(), 5, 5, format,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertRawChannels(image, 5, 5, red, green);
    }

    /// <summary>
    ///     A partial image keeps the first three entries of each stored four-texel row instead of compacting selector
    ///     bits.
    /// </summary>
    [Fact]
    public void CroppedBlockKeepsSelectorRowStride()
    {
        var source = Convert.FromHexString("E70E88C6FA88C6FA");

        var image = Bc4Bc5Decoder.Decode(source, 3, 3, Bc4Bc5Format.Bc4Unorm,
            cancellationToken: TestContext.Current.CancellationToken);

        AssertRawChannels(image, 3, 3, [231, 14, 200, 138, 107, 76, 231, 14, 200], new byte[9]);
    }

    /// <summary>
    ///     Encoded length includes complete edge blocks and remains a checked long calculation for huge positive
    ///     dimensions.
    /// </summary>
    /// <param name="width">The positive image width.</param>
    /// <param name="height">The positive image height.</param>
    /// <param name="format">The explicit block format.</param>
    /// <param name="expectedBytes">The independently calculated exact extent.</param>
    [Theory]
    [InlineData(1, 1, Bc4Bc5Format.Bc4Unorm, 8L)]
    [InlineData(1, 1, Bc4Bc5Format.Bc5Unorm, 16L)]
    [InlineData(5, 7, Bc4Bc5Format.Bc4Unorm, 32L)]
    [InlineData(3, 9, Bc4Bc5Format.Bc5Unorm, 48L)]
    [InlineData(5, 5, Bc4Bc5Format.Bc5Unorm, 64L)]
    [InlineData(int.MaxValue, 1, Bc4Bc5Format.Bc4Unorm, 4294967296L)]
    [InlineData(int.MaxValue, int.MaxValue, Bc4Bc5Format.Bc5Unorm, 4611686018427387904L)]
    public void EncodedLengthPreservesCompleteBlocksAndLongArithmetic(int width, int height, Bc4Bc5Format format,
        long expectedBytes)
    {
        Assert.Equal(expectedBytes, Bc4Bc5Decoder.GetEncodedLength(width, height, format));
    }

    /// <summary>Incomplete storage and unexplained trailing bytes are rejected before any image is produced.</summary>
    /// <param name="format">The explicit block format.</param>
    /// <param name="requiredBytes">The exact extent for a five-by-four image.</param>
    [Theory]
    [InlineData(Bc4Bc5Format.Bc4Unorm, 16)]
    [InlineData(Bc4Bc5Format.Bc5Unorm, 32)]
    public void EncodedStorageMustMatchItsExactDeclaredExtent(Bc4Bc5Format format, int requiredBytes)
    {
        Assert.Throws<InvalidDataException>(() => Bc4Bc5Decoder.Decode(new byte[requiredBytes - 1], 5, 4, format,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => Bc4Bc5Decoder.Decode(new byte[requiredBytes + 1], 5, 4, format,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => Bc4Bc5Decoder.Decode([], 5, 4, format,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid dimensions are rejected consistently by extent calculation and decoding.</summary>
    /// <param name="width">An invalid width or a valid width paired with an invalid height.</param>
    /// <param name="height">An invalid height or a valid height paired with an invalid width.</param>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(4, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void NonpositiveDimensionsCannotReachAllocation(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Bc4Bc5Decoder.GetEncodedLength(width, height, Bc4Bc5Format.Bc4Unorm));
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc4Bc5Decoder.Decode([], width, height, Bc4Bc5Format.Bc4Unorm,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown format values cannot silently select a signed or default channel interpretation.</summary>
    /// <param name="formatValue">An integer outside the explicitly supported UNORM pair.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void OnlyExplicitUnormFormatsAreAdmitted(int formatValue)
    {
        var format = (Bc4Bc5Format)formatValue;
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc4Bc5Decoder.GetEncodedLength(1, 1, format));
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc4Bc5Decoder.Decode([], 1, 1, format,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The inclusive decoded budget counts every RGBA byte even though BC4 and BC5 store fewer channels.</summary>
    /// <param name="format">The explicit format.</param>
    /// <param name="sourceHex">One constant-128 encoded texel's complete stored block.</param>
    [Theory]
    [InlineData(Bc4Bc5Format.Bc4Unorm, "8080000000000000")]
    [InlineData(Bc4Bc5Format.Bc5Unorm, "80800000000000008080000000000000")]
    public void DecodedBudgetIsPositiveAndInclusiveOfAllFourComponents(Bc4Bc5Format format, string sourceHex)
    {
        var source = Convert.FromHexString(sourceHex);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc4Bc5Decoder.Decode(source, 1, 1, format, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc4Bc5Decoder.Decode(source, 1, 1, format, -1, token));
        Assert.Throws<InvalidDataException>(() => Bc4Bc5Decoder.Decode(source, 1, 1, format, 3, token));

        var image = Bc4Bc5Decoder.Decode(source, 1, 1, format, 4, token);

        Assert.Equal(4, image.Pixels.Length);
        AssertRawChannels(image, 1, 1, [128], [format == Bc4Bc5Format.Bc5Unorm ? (byte)128 : (byte)0]);
    }

    /// <summary>Managed-array admission remains effective even when the caller's byte budget is extremely large.</summary>
    [Fact]
    public void HugeDecodedDimensionsFailBeforeRequiringPayloadOrPixelStorage()
    {
        Assert.Throws<InvalidDataException>(() => Bc4Bc5Decoder.Decode([], int.MaxValue, int.MaxValue,
            Bc4Bc5Format.Bc5Unorm, long.MaxValue, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => Bc4Bc5Decoder.Decode([], Array.MaxLength / 4 + 1, 1,
            Bc4Bc5Format.Bc4Unorm, long.MaxValue, TestContext.Current.CancellationToken));
    }

    /// <summary>Each successful decode owns independent storage and remains stable after the borrowed source is changed.</summary>
    [Fact]
    public void DecodedPixelsDoNotAliasSourceOrAnotherOutput()
    {
        var source = Convert.FromHexString("80800000000000001212000000000000");
        var original = source.ToArray();
        var first = Bc4Bc5Decoder.Decode(source, 1, 1, Bc4Bc5Format.Bc5Unorm,
            cancellationToken: TestContext.Current.CancellationToken);
        var second = Bc4Bc5Decoder.Decode(source, 1, 1, Bc4Bc5Format.Bc5Unorm,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(original, source);
        Assert.False(first.Pixels.Equals(second.Pixels));
        source.AsSpan().Clear();
        AssertRawChannels(first, 1, 1, [128], [18]);
        AssertRawChannels(second, 1, 1, [128], [18]);
    }

    /// <summary>
    ///     Cancellation preserves its original token and prevents allocation or argument admission from publishing
    ///     pixels.
    /// </summary>
    [Fact]
    public void PreCanceledDecodePublishesNoImageAndLeavesSourceUnchanged()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var source = Convert.FromHexString("8080000000000000");
        var original = source.ToArray();

        var failure = Assert.Throws<OperationCanceledException>(() => Bc4Bc5Decoder.Decode(source, 1, 1,
            Bc4Bc5Format.Bc4Unorm, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => Bc4Bc5Decoder.Decode([], 0, 0,
            (Bc4Bc5Format)(-1), 0, cancellation.Token));
        Assert.Equal(original, source);
    }

    /// <summary>Compares every output channel with literal raw-component expectations, including blue zero and opaque alpha.</summary>
    /// <param name="image">The normalized decoded result.</param>
    /// <param name="width">The expected cropped image width.</param>
    /// <param name="height">The expected cropped image height.</param>
    /// <param name="red">The expected raw red channel in row-major order.</param>
    /// <param name="green">The expected raw green channel in row-major order.</param>
    private static void AssertRawChannels(DecodedImage image, int width, int height, byte[] red, byte[] green)
    {
        Assert.Equal((width, height), (image.Width, image.Height));
        Assert.Equal(width * height, red.Length);
        Assert.Equal(red.Length, green.Length);
        var expected = new byte[red.Length * 4];
        for (var pixel = 0; pixel < red.Length; pixel++)
        {
            expected[pixel * 4] = red[pixel];
            expected[pixel * 4 + 1] = green[pixel];
            expected[pixel * 4 + 3] = byte.MaxValue;
        }

        Assert.Equal(expected, image.Pixels.ToArray());
    }
}
